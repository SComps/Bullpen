using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace BullPen.Core
{
    /// <summary>
    /// Cross-platform (Windows + Linux) managed SSH-2 interactive PTY transport powered by SSH.NET.
    /// Shared by all non-3270 BullPen terminals: DEC VT100, DEC VT220, Data General Dasher D2 (6053),
    /// DECwriter III (LA120), and Teletype ASR-33.
    /// Supports Password, Keyboard-Interactive (PAM / OpenVMS / BSD), and Private Key auth.
    /// </summary>
    public sealed class SshTerminalTransport : IDisposable
    {
        private readonly object _sendLock = new object();
        private SshClient _client;
        private ShellStream _shell;
        private CancellationTokenSource _cts;

        public bool IsConnected => _client != null && _client.IsConnected && _shell != null;

        public static bool HasUnencryptedDefaultKey()
        {
            string sshDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh");
            foreach (string name in new[] { "id_ed25519", "id_ecdsa", "id_rsa" })
            {
                string candidate = Path.Combine(sshDir, name);
                if (File.Exists(candidate))
                {
                    try { using var _ = new PrivateKeyFile(candidate); return true; }
                    catch { }
                }
            }
            return false;
        }

        public async Task ConnectAsync(
            string host,
            int port,
            string username,
            string password,
            string keyPath,
            string termName,
            uint cols,
            uint rows,
            Action<byte[], int> onData,
            Action<string> onDisconnected,
            bool keysOnly = false)
        {
            Disconnect();

            host = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
            port = (port > 0 && port <= 65535) ? port : 22;
            username = (username ?? "").Trim();
            password ??= "";
            keyPath = ExpandPath(keyPath);

            if (string.IsNullOrEmpty(username))
                throw new InvalidOperationException("SSH username is required.");

            var authMethods = new List<AuthenticationMethod>();

            // 1. Optional private key authentication (with optional passphrase)
            if (!string.IsNullOrEmpty(keyPath))
            {
                if (!File.Exists(keyPath))
                    throw new FileNotFoundException($"SSH private key not found: {keyPath}");

                var keyFile = string.IsNullOrEmpty(password)
                    ? new PrivateKeyFile(keyPath)
                    : new PrivateKeyFile(keyPath, password);
                authMethods.Add(new PrivateKeyAuthenticationMethod(username, keyFile));
            }
            else if (string.IsNullOrEmpty(password))
            {
                // Auto-try standard user keys when neither password nor explicit key path was supplied
                string sshDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh");
                foreach (string name in new[] { "id_ed25519", "id_ecdsa", "id_rsa" })
                {
                    string candidate = Path.Combine(sshDir, name);
                    if (File.Exists(candidate))
                    {
                        try { authMethods.Add(new PrivateKeyAuthenticationMethod(username, new PrivateKeyFile(candidate))); }
                        catch { /* encrypted key without passphrase — skip */ }
                    }
                }
            }

            // 2. Password & Keyboard-Interactive (covers OpenSSH, PAM, OpenVMS TCPIP$SSH, FreeBSD, etc.)
            if (!keysOnly && (!string.IsNullOrEmpty(password) || authMethods.Count == 0))
            {
                authMethods.Add(new PasswordAuthenticationMethod(username, password));

                var kbdAuth = new KeyboardInteractiveAuthenticationMethod(username);
                string pwdCopy = password;
                kbdAuth.AuthenticationPrompt += (_, e) =>
                {
                    foreach (var prompt in e.Prompts)
                        prompt.Response = pwdCopy;
                };
                authMethods.Add(kbdAuth);
            }

            if (authMethods.Count == 0)
                throw new SshAuthenticationException("No SSH authentication method available.");

            var connInfo = new ConnectionInfo(host, port, username, authMethods.ToArray())
            {
                Timeout = TimeSpan.FromSeconds(10)
            };

            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            await Task.Run(() =>
            {
                _client = new SshClient(connInfo);
                _client.KeepAliveInterval = TimeSpan.FromSeconds(20);
                _client.Connect();

                var termModes = new Dictionary<TerminalModes, uint>
                {
                    { TerminalModes.ECHO, 1 }
                };
                _shell = _client.CreateShellStream(
                    string.IsNullOrWhiteSpace(termName) ? "vt220" : termName,
                    cols,
                    rows,
                    0,
                    0,
                    4096,
                    termModes);
            }, ct);

            _ = Task.Run(() => ReadLoopAsync(onData, onDisconnected, ct), ct);
        }

        public void Send(byte[] data)
        {
            if (data == null || data.Length == 0 || _shell == null) return;
            lock (_sendLock)
            {
                try
                {
                    _shell.Write(data, 0, data.Length);
                    _shell.Flush();
                }
                catch { }
            }
        }

        public void Resize(uint cols, uint rows)
        {
            if (_shell == null || !IsConnected) return;
            lock (_sendLock)
            {
                try
                {
                    _shell.ChangeWindowSize(cols, rows, 0, 0);
                }
                catch { }
            }
        }

        private async Task ReadLoopAsync(Action<byte[], int> onData, Action<string> onDisconnected, CancellationToken ct)
        {
            var buf = new byte[4096];
            string reason = "SSH session closed";
            try
            {
                while (!ct.IsCancellationRequested && _shell != null && _client != null && _client.IsConnected)
                {
                    int n = await _shell.ReadAsync(buf, 0, buf.Length, ct);
                    if (n <= 0) break;
                    onData?.Invoke(buf, n);
                }
            }
            catch (OperationCanceledException)
            {
                reason = "Disconnected";
            }
            catch (Exception ex)
            {
                reason = $"SSH disconnected: {ex.Message}";
            }
            finally
            {
                if (!ct.IsCancellationRequested)
                    onDisconnected?.Invoke(reason);
            }
        }

        public void Disconnect()
        {
            try { _cts?.Cancel(); } catch { }
            lock (_sendLock)
            {
                try { _shell?.Dispose(); } catch { }
                try
                {
                    if (_client != null && _client.IsConnected)
                        _client.Disconnect();
                }
                catch { }
                try { _client?.Dispose(); } catch { }
                _shell = null;
                _client = null;
            }
            try { _cts?.Dispose(); } catch { }
            _cts = null;
        }

        public void Dispose() => Disconnect();

        private static string ExpandPath(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string p = raw.Trim();
            if (p.StartsWith("~/") || p.StartsWith("~\\"))
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return Path.Combine(home, p.Substring(2));
            }
            return p;
        }
    }
}
