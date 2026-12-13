using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace BullPen.Core
{
    public sealed class ActiveProfileManifest
    {
        public string ActiveProfile { get; set; } = "Default";
    }

    public sealed class ProfileMetadata
    {
        public string Name { get; set; } = "Default";
        public string CreatedUtc { get; set; } = "";
        public string ModifiedUtc { get; set; } = "";
    }

    /// <summary>
    /// Manages portable user profiles stored directly in a UserData directory
    /// under the BullPen executable (or project root when running from the editor).
    /// Each profile holds its own room layout, terminal/printer TCP/IP connections,
    /// graphics settings, and printer output directory.
    /// </summary>
    public static class ProfileManager
    {
        private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        private static bool _initialized;
        private static string _activeProfile = "Default";

        public static string BaseExecutableDirectory
        {
            get
            {
                if (!OS.HasFeature("editor"))
                {
                    string exeDir = Path.GetDirectoryName(OS.GetExecutablePath());
                    if (!string.IsNullOrWhiteSpace(exeDir))
                        return exeDir;
                }
                string resDir = ProjectSettings.GlobalizePath("res://").TrimEnd('/', '\\');
                return string.IsNullOrWhiteSpace(resDir) ? AppContext.BaseDirectory : resDir;
            }
        }

        public static string UserDataRoot => Path.Combine(BaseExecutableDirectory, "UserData");
        public static string ProfilesRoot => Path.Combine(UserDataRoot, "Profiles");
        public static string DocumentsRoot => Path.Combine(BaseExecutableDirectory, "Documents");
        public static string ActiveManifestPath => Path.Combine(UserDataRoot, "active_profile.json");

        public static string ActiveProfileName
        {
            get
            {
                EnsureInitialized();
                return _activeProfile;
            }
        }

        public static string ActiveProfileDirectory => GetProfileDirectory(ActiveProfileName);
        public static string ActiveLayoutPath => Path.Combine(ActiveProfileDirectory, "layout.json");
        public static string ActiveGraphicsPath => Path.Combine(ActiveProfileDirectory, "graphics.json");
        public static string ActiveSavedHostsPath => Path.Combine(ActiveProfileDirectory, "saved_hosts.json");
        public static string ActivePrintoutsDirectory => Path.Combine(ActiveProfileDirectory, "PrintOutput");
        public static string ActiveCardDecksDirectory => Path.Combine(ActiveProfileDirectory, "CardDecks");
        public static string ActivePaperTapesDirectory => Path.Combine(ActiveProfileDirectory, "PaperTapes");

        public static List<string> LoadSavedHosts()
        {
            EnsureInitialized();
            try
            {
                if (File.Exists(ActiveSavedHostsPath))
                {
                    var list = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(ActiveSavedHostsPath), JsonOpts);
                    if (list != null) return list;
                }
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[ProfileManager] Failed to load saved_hosts.json: {ex.Message}");
            }
            return new List<string>();
        }

        public static void SaveSavedHosts(List<string> hosts)
        {
            EnsureInitialized();
            try
            {
                Directory.CreateDirectory(ActiveProfileDirectory);
                File.WriteAllText(ActiveSavedHostsPath, JsonSerializer.Serialize(hosts ?? new List<string>(), JsonOpts));
                TouchActiveProfile();
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[ProfileManager] Failed to save saved_hosts.json: {ex.Message}");
            }
        }

        public static event Action<string> ActiveProfileChanged;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            try
            {
                Directory.CreateDirectory(UserDataRoot);
                Directory.CreateDirectory(ProfilesRoot);

                // Prevent Godot exporter from ever packing local UserData into .pck
                string gdIgnore = Path.Combine(UserDataRoot, ".gdignore");
                if (!File.Exists(gdIgnore))
                    File.WriteAllText(gdIgnore, "");

                if (File.Exists(ActiveManifestPath))
                {
                    var mf = JsonSerializer.Deserialize<ActiveProfileManifest>(File.ReadAllText(ActiveManifestPath), JsonOpts);
                    if (mf != null && !string.IsNullOrWhiteSpace(mf.ActiveProfile))
                        _activeProfile = SanitizeProfileName(mf.ActiveProfile);
                }

                string profDir = GetProfileDirectory(_activeProfile);
                Directory.CreateDirectory(profDir);
                EnsureMetadataFile(_activeProfile);
                SaveActiveManifest();
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[ProfileManager] Initialization warning: {ex.Message}");
            }
        }

        public static string GetProfileDirectory(string profileName)
        {
            return Path.Combine(ProfilesRoot, SanitizeProfileName(profileName));
        }

        public static List<string> ListProfiles()
        {
            EnsureInitialized();
            var list = new List<string>();
            if (Directory.Exists(ProfilesRoot))
            {
                foreach (string dir in Directory.GetDirectories(ProfilesRoot))
                {
                    string name = Path.GetFileName(dir);
                    if (!string.IsNullOrWhiteSpace(name))
                        list.Add(name);
                }
            }
            if (list.Count == 0)
            {
                Directory.CreateDirectory(GetProfileDirectory("Default"));
                list.Add("Default");
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        public static bool ProfileExists(string profileName)
        {
            EnsureInitialized();
            return Directory.Exists(GetProfileDirectory(profileName));
        }

        public static string SwitchActiveProfile(string profileName)
        {
            EnsureInitialized();
            string safe = SanitizeProfileName(profileName);
            Directory.CreateDirectory(GetProfileDirectory(safe));
            EnsureMetadataFile(safe);
            _activeProfile = safe;
            SaveActiveManifest();
            ActiveProfileChanged?.Invoke(_activeProfile);
            return _activeProfile;
        }

        public static string SaveProfileSnapshot(string profileName, RoomLayoutData layout, GraphicsSettingsData graphics)
        {
            EnsureInitialized();
            string safe = SanitizeProfileName(profileName);
            string dir = GetProfileDirectory(safe);
            Directory.CreateDirectory(dir);

            if (layout != null)
            {
                RoomLayoutStorage.Sanitize(layout);
                File.WriteAllText(Path.Combine(dir, "layout.json"), RoomLayoutStorage.SerializeToJson(layout));
            }
            if (graphics != null)
            {
                File.WriteAllText(Path.Combine(dir, "graphics.json"), JsonSerializer.Serialize(graphics, JsonOpts));
            }

            TouchMetadataFile(safe);
            _activeProfile = safe;
            SaveActiveManifest();
            ActiveProfileChanged?.Invoke(_activeProfile);
            return safe;
        }

        public static bool DuplicateProfile(string sourceProfile, string newProfileName, out string createdName)
        {
            EnsureInitialized();
            createdName = SanitizeProfileName(newProfileName);
            string srcDir = GetProfileDirectory(sourceProfile);
            string dstDir = GetProfileDirectory(createdName);
            if (!Directory.Exists(srcDir))
                return false;

            Directory.CreateDirectory(dstDir);
            foreach (string file in new[] { "layout.json", "graphics.json" })
            {
                string srcFile = Path.Combine(srcDir, file);
                if (File.Exists(srcFile))
                    File.Copy(srcFile, Path.Combine(dstDir, file), overwrite: true);
            }
            TouchMetadataFile(createdName);
            return true;
        }

        public static bool DeleteProfile(string profileName)
        {
            EnsureInitialized();
            var all = ListProfiles();
            if (all.Count <= 1)
                return false;

            string safe = SanitizeProfileName(profileName);
            string dir = GetProfileDirectory(safe);
            if (!Directory.Exists(dir))
                return false;

            try
            {
                Directory.Delete(dir, recursive: true);
                if (string.Equals(_activeProfile, safe, StringComparison.OrdinalIgnoreCase))
                {
                    var remaining = ListProfiles();
                    _activeProfile = remaining.Count > 0 ? remaining[0] : "Default";
                    SaveActiveManifest();
                    ActiveProfileChanged?.Invoke(_activeProfile);
                }
                return true;
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[ProfileManager] Failed to delete profile '{safe}': {ex.Message}");
                return false;
            }
        }

        public static void TouchActiveProfile()
        {
            EnsureInitialized();
            TouchMetadataFile(_activeProfile);
        }

        public static string SanitizeProfileName(string raw)
        {
            string s = (raw ?? "").Trim();
            foreach (char c in Path.GetInvalidFileNameChars())
                s = s.Replace(c, '_');
            s = s.Trim('.', ' ');
            return string.IsNullOrWhiteSpace(s) ? "Default" : s;
        }

        private static void SaveActiveManifest()
        {
            try
            {
                var mf = new ActiveProfileManifest { ActiveProfile = _activeProfile };
                File.WriteAllText(ActiveManifestPath, JsonSerializer.Serialize(mf, JsonOpts));
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[ProfileManager] Failed to write active_profile.json: {ex.Message}");
            }
        }

        private static void EnsureMetadataFile(string safeName)
        {
            string path = Path.Combine(GetProfileDirectory(safeName), "profile.json");
            if (!File.Exists(path))
                TouchMetadataFile(safeName);
        }

        private static void TouchMetadataFile(string safeName)
        {
            try
            {
                string dir = GetProfileDirectory(safeName);
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "profile.json");
                string now = DateTime.UtcNow.ToString("O");
                ProfileMetadata meta = null;
                if (File.Exists(path))
                {
                    try { meta = JsonSerializer.Deserialize<ProfileMetadata>(File.ReadAllText(path), JsonOpts); }
                    catch { }
                }
                meta ??= new ProfileMetadata { Name = safeName, CreatedUtc = now };
                meta.Name = safeName;
                if (string.IsNullOrWhiteSpace(meta.CreatedUtc)) meta.CreatedUtc = now;
                meta.ModifiedUtc = now;
                File.WriteAllText(path, JsonSerializer.Serialize(meta, JsonOpts));
            }
            catch { }
        }
    }
}
