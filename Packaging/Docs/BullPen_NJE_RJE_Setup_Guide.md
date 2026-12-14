# BullPen IBM NJE / RJE Workstation Setup Guide
### MVS-TK5 (MVS 3.8J + NJE38 & JES2 RJE), MVS/ESA – z/OS, VM/370 CE, and VM/ESA – z/VM

---

## 1. Overview & Architecture (For First-Time Users)

If you are new to mainframe networking, it helps to understand **why** setting up NJE or RJE involves **three layers** that must all agree with one another:

```text
+-----------------------------------+       TCP/IP Socket       +--------------------------------------+
|  BullPen 3D NJE/RJE Station       | <=======================> |  Hercules Emulator (conf/tk5.cnf)    |
|  - Protocol: NJE-TCP or RJE-3780  |   Port 1175 / 175 / 3780  |  - Bridges TCP <-> virtual 2703 CUU  |
|  - Local Node / RMT#              |                           +------------------+-------------------+
|  - Remote Node                    |                                              | Virtual I/O Channel
+-----------------------------------+                                              v (e.g., CUU 0040 / 0020)
                                                                +--------------------------------------+
                                                                |  MVS 3.8J / TK5 Operating System     |
                                                                |  - MVS IOGEN knows the 2703 CUU      |
                                                                |  - NJE38 (NJE) or JES2 (RJE) drives  |
                                                                |    that CUU and routes jobs/SYSOUT   |
                                                                +--------------------------------------+
```

Every connection failure comes down to a mismatch between those three layers (wrong port, wrong CUU device address, wrong node name, or line not started).

### Choosing Between RJE and NJE on MVS-TK5

| Feature | **Method 1: BSC RJE (IBM 3780) via Stock JES2** *(Recommended for TK5 Jobs & SYSOUT)* | **Method 2: TCP/IP NJE via NJE38** *(Commands, Messages & File Transfer)* |
| :--- | :--- | :--- |
| **Protocol in BullPen** | `BSC RJE 3780 (Hercules 2703)` | `TCP/IP NJE (VMNET — Port 175)` |
| **TK5 TCP Port** | **`37801`** (`LINE1` / `0670` — pre-configured in stock TK5!) | **`1175`** (configured in `conf/tcpnje` on `0090`) |
| **Mainframe Software** | **Built-in MVS 3.8J JES2** (`LINE1–4` / `RMT1–4`) | **NJE38 v2.5.0** (pre-installed in MVS-TK5) |
| **Hercules Driver** | Standard `2703` BSC (`0670–0673` already active in TK5) | `TCPNJE 2703` in `conf/tcpnje` (`0090–0097`) |
| **Capabilities** | **Zero-config on stock TK5**: Remote JCL job submission (`R1.RD1`), automatic greenbar SYSOUT printing back to BullPen (`R1.PR1`), `/*$...` JES2 commands | Peer-to-peer NJE: live operator commands (`Q SYSTEM`, `D NODES`, `D TIME`, `D FILES`), messages, and `XMIT`/`RECEIVE` file spooling *(Note: per the NJE38 manual p. 39, NJE38 does not execute JCL jobstreams on MVS 3.8J)* |

---

## 2. MVS-TK5 (MVS 3.8J) — Complete Live-Verified Setup

### Method 1: Stock MVS-TK5 JES2 — BSC RJE (IBM 3780) *(Works Out of the Box!)*

Stock MVS-TK5 **already ships with four active JES2 RJE lines (`LINE1–LINE4` on `0670–0673`, ports `37801–37804`)** configured for IBM 3780 workstations (`RMT1–RMT4`). **No Hercules or MVS config edits are required!**

#### Step 1 — Verify TK5's Active RJE Lines on the Hercules Console
On the Hercules console (`herc =====>`), run:
```text
/$DU
devlist 670
```
You should see:
```text
$HASP000 LINE1   670 ACTIVE   (RMT1)
$HASP000 LINE2   671 ACTIVE   (RMT2)
$HASP000 LINE3   672 ACTIVE   (RMT3)
$HASP000 LINE4   673 ACTIVE   (RMT4)
HHC02279I 0:0670 2703 BSC STA=DISA CN=NO, EIB=NO OP=ENABLE IO[3] open busy
```
*(If `LINE1` ever drains after a disconnect, restart it with `/$sline1`.)*

#### Step 2 — Connect from BullPen's IBM NJE/RJE Communications Station
1. In BullPen, press **`M`** → place an **IBM NJE/RJE Communications Station** in your room.
2. Walk up to it and press **`E`** (or Click) to open the Console (or **`T` / Right-Click** for direct 3D screen focus).
3. Enter these exact settings:
   - **Protocol**: `BSC RJE 3780 (Hercules 2703)`
   - **Host**: `127.0.0.1` *(or the LAN IP of the PC running Hercules)*
   - **Port**: **`37801`** *(for `RMT1`/`0670`; `37802`–`37804` correspond to `RMT2`–`RMT4`)*
   - **Local Node / RMT#**: **`REMOTE1`**
   - **Password**: *(leave blank)*
4. Click **Connect Link** — BullPen dials `0670`, exchanges `ENQ` / `ACK0`, sends `/*SIGNON REMOTE1`, and the modem's **CAR** and **SYN** LEDs light up!

#### Step 3 — Submit a Batch JCL Job & Receive Greenbar SYSOUT Automatically
In the **Submit Job (Card Hopper)** tab, paste (or load from `CardDecks/` punched on your IBM 029 Keypunch) a JCL deck with **`/*ROUTE PRINT RMT1`** right after the `JOB` card:
```jcl
//HERC01A  JOB (ACCT),CLASS=A,MSGCLASS=A,MSGLEVEL=(1,1),USER=HERC01,
// PASSWORD=CUL8TR
/*ROUTE PRINT RMT1
//STEP01   EXEC PGM=IEBGENER,REGION=8M
//SYSPRINT DD SYSOUT=*
//SYSUT1   DD DSN=SYS1.PARMLIB(JES2PARM),DISP=SHR
//SYSUT2   DD SYSOUT=A
//SYSIN    DD DUMMY
//
```
Click **Transmit Job**:
- JES2 immediately reads the job via `R1.RD1`, executes it, and streams the full JES2 banner + job log + `SYSUT2` listing straight back over `R1.PR1` to BullPen!
- The **IBM Proprinter XL** on the desk prints the output and saves a formatted **IBM Plex Mono Greenbar PDF** under **Received SYSOUT (Tabletop Printer) → Open Greenbar PDF**.

---

### Method 2: MVS-TK5 with NJE38 v2.5.0 + Hercules `TCPNJE` (Commands, Messages & File Transfer)

> **Important NJE38 Note (Page 39 of Bob Polmanter's *NJE38 Guide*):** NJE38 is a standalone NJE subsystem (not part of JES2). It handles **live NJE commands (`Q SYSTEM`, `D NODES`, `D TIME`, `D FILES`, `D ACTIVE`)**, **operator messages**, and **`TRANSMIT`/`RECEIVE` file spooling**, but it **never submits received JCL for execution**. For remote JCL execution on TK5, use **Method 1 (BSC RJE 3780)** above.

#### Step 1 — Configure Hercules (`conf/tcpnje`)
TK5 has a dedicated Hercules configuration file **`conf/tcpnje`** (device addresses **`0090–0097`**). Open `conf/tcpnje` and uncomment/edit line `0090`:

```text
0090 tcpnje 2703 connect=0 lnode=TK5 rnode=BPEN lport=1175 rport=1176 rhost=127.0.0.1
```

**Critical parameters (verified on SDL Hercules Hyperion 4.x):**
- **`connect=0`**: **Required** for passive listening! *(Do **not** use `dial=IN` on `tcpnje` — `dial=IN` is a `2703` option, and leaving `connect=1` active causes `w32_select mixed set(s)` errors on Windows.)*
- **`lport=1175` / `rport=1176`**: When `rhost=127.0.0.1`, `rport` **must differ** from `lport` (otherwise Hercules connects to itself and MVS reports `NJE070E CSW 0E000000`).
- **`lnode=TK5`** / **`rnode=BPEN`**: 1–8 uppercase alphanumeric characters (`A–Z`, `0–9`) matching `NJE38.CONFIG(CONFIG00)` and BullPen.

Restart Hercules cleanly after editing `conf/tcpnje` and verify with `devlist 090`.

#### Step 2 — Configure `NJE38.CONFIG(CONFIG00)` in TK5
Log on to TSO as **`HERC01`** (password `CUL8TR`), open RPF/RFE, and edit **`NJE38.CONFIG(CONFIG00)`**:
```text
*-- Local parameters
LOCAL TK5       DEFUSER HERC01
*-- Physical links to remote nodes
LINK  BPEN      LINE 090   AUTO YES   BUFF 1012
*-- Authorized users
AUTH  HERC01    AT TK5
AUTH  HERC01    AT BPEN
AUTH  OP        AT BPEN
```
*(Adding `AUTH OP AT BPEN` authorizes BullPen's NJE console to run privileged NJE38 commands in addition to query commands.)*

#### Step 3 — Vary Line `090` Online & Start `NJE38`
On the Hercules console (`herc =====>`):
```text
/v 090,online
/s nje38
```
*(Note: MVS 3.8J `VARY` requires a **3-digit** address `090`, not `0090`.)*
You should see:
```text
NJE000I NJE38  v2.5.0
NJE049I Using configuration NJE38.CONFIG(CONFIG00)
NJE001I Initialization complete for local node TK5
NJE002I Activating link BPEN
NJE141I Line 090 ready for connection to link BPEN
```

#### Step 4 — Connect & Test from BullPen
1. In BullPen's **IBM NJE/RJE Console**:
   - **Protocol**: `TCP/IP NJE (VMNET — Port 175)`
   - **Host**: `127.0.0.1`, **Port**: `1175`
   - **Local Node / RMT#**: `BPEN`, **Remote Node**: `TK5`
2. Click **Connect Link** — Hercules logs **`NJE142I Link BPEN line 090 connected`** and **`NJE905I Signon of link BPEN complete, buffer size=1012`**!
3. Open **Console & Messages** and click **`Q SYSTEM`** (or type `D NODES`, `D TIME`, `D FILES`, `D ACTIVE`) — TK5's `NJE012I` status table appears live in BullPen!
4. To send a dataset/file from TK5 TSO to BullPen's tabletop printer, run from TSO `READY`:
   ```text
   XMIT BPEN.HERC01 DA('SYS1.JES2PARM(JES2PARM)')
   ```

---

### TK5 Troubleshooting Quick Reference

| Symptom | Most Likely Cause | Fix |
| :--- | :--- | :--- |
| `IEE308I VARY TERM LENGTH ERROR` on `/v 0090,online` | MVS 3.8J `VARY` requires 3-digit CUU | Use **`/v 090,online`** (3 digits) |
| `HHC90000D w32_select: mixed set(s)` on `0090:TCPNJE` | `connect=0` missing (or `dial=IN` used instead) | Set **`connect=0`** in `conf/tcpnje` and remove `dial=IN` |
| `NJE070E i/o error 090 CSW 0E000000` on `s nje38` | `rport` equals `lport` on `127.0.0.1` | Set **`lport=1175 rport=1176`** in `conf/tcpnje` |
| `NJE030E Command not executed: user from unknown node` | Local Node in BullPen doesn't match `LINK` in `CONFIG00` | Ensure `Local Node` = `BPEN` (matching `LINK BPEN`) and add `AUTH OP AT BPEN` |
| RJE 3780 gets `Connection refused` on port `3780` | Stock TK5 maps `0670` (`LINE1`) to port `37801` | Set **Port = `37801`** and **Local Node / RMT# = `REMOTE1`** |
| RJE `LINE1` drained after disconnect | JES2 drained `LINE1` | Run **`/$sline1`** on the Hercules console |
| Job executes on TK5 but prints on TK5 `PRINTER1` instead of BullPen | Missing `/*ROUTE PRINT RMT1` | Add **`/*ROUTE PRINT RMT1`** right after the `JOB` card (before the first `EXEC` card) |

---

## 3. MVS/ESA, OS/390, and z/OS (JES2)

Modern MVS/z/OS JES2 includes **native TCP/IP NJE (`VMNET`, Port `175`)** with zero external bridges required.

### Step 1 — Prerequisites
- Active **z/OS Communications Server (TCP/IP)** stack.
- Port `175` reserved in z/OS `PROFILE.TCPIP`:
```text
175 TCP JES2    ; NJE over TCP/IP (VMNET)
```
*(If using AT-TLS on port `2252`, configure a non-TLS port `175` socket for cleartext LAN/lab connections or terminate TLS via a local stunnel proxy.)*

### Step 2 — JES2 Initialization Deck (`JES2PARM`)
```text
NJEDEF   OWNNODE=1,NODENUM=10,LINENUM=10
NODE(1)  NAME=ZOS1
NODE(2)  NAME=BULLPEN,AUTH=(DEVICE=YES,JOB=YES,NET=NO,SYSTEM=NO)

NETSRV(1) SOCKET=LOCAL175
SOCKET(LOCAL175) NODE=1,IPADDR=*LOCAL,PORT=175,NETSRV=1
SOCKET(BULLPEN)  NODE=2,IPADDR=192.168.1.50,PORT=175,NETSRV=1

LINE(1)  UNIT=TCP,REST=0
```
*(Replace `192.168.1.50` with the IP address of the workstation running BullPen, or omit `IPADDR=` on `SOCKET(BULLPEN)` to allow inbound connections from any IP.)*

### Step 3 — Start the JES2 TCP/IP NJE Server & Line
```text
$S NETSRV(1)
$S LINE(1)
$DN
```
*(To initiate outbound from z/OS instead of inbound from BullPen, run `$SN,S=BULLPEN`.)*

### Step 4 — Connect & Test from BullPen
1. **Protocol** = `TCP/IP NJE (VMNET — Port 175)`
2. **Host** = `<z/OS IP>`, **Port** = `175`
3. **Local Node** = `BULLPEN`, **Remote Node** = `ZOS1`
4. Click **Connect Link**, test `$DN` / `$DA` in Console, and submit JCL with `/*ROUTE PRINT BULLPEN.USER1`.

---

## 4. VM/370 CE (SixPack / Hercules) — RSCS

On VM, **RSCS** (*Remote Spooling Communications Subsystem*) runs in the `RSCS` service virtual machine and handles both RJE and NJE.

### Option A: Stock VM/370 RSCS — BSC RJE (`2703` / `3780`)
1. **Hercules (`hercules.cnf`)**:
```text
0020  2703  lport=3780 dial=in lnctl=bsc
```
Attach `0020` to `RSCS` in `USER DIRECT` (`DEDICATE 020 020`) or dynamically via `CP ATTACH 020 RSCS 020`.
2. **`RSCS CONFIG`** (on `RSCS 191` minidisk):
```text
LOCAL  VM370CE
LINKDEFINE  REMOTE1  TYPE 3780  LINE 020  CLASS *
```
3. **Start RSCS & Link**:
```text
AUTOLOG RSCS
SMSG RSCS START REMOTE1
SMSG RSCS QUERY LINKS
```
4. **Print from CMS to BullPen**:
```text
CP SPOOL PRT TO RSCS
TAG DEV PRT REMOTE1
PRINT PROFILE EXEC
```
Connect BullPen with **Protocol = `BSC RJE 3780 (Hercules 2703)`**, **Host = `127.0.0.1`**, **Port = `3780`**, **Local Node / RMT# = `REMOTE1`**.

### Option B: VM/370 CE + RSCS `TCPNJE`
1. Define a `TCPNJE` device in `hercules.cnf` (e.g. `0400 TCPNJE 2703 lport=1175 lnode=VM370CE rnode=BULLPEN dial=IN`) and `DEDICATE 400 400` to `RSCS`.
2. In `RSCS CONFIG`:
```text
LOCAL  VM370CE
LINKDEFINE  BULLPEN  TYPE TCPNJE  LINE 400  CLASS *
PARM        BULLPEN  HOST=127.0.0.1  PORT=1175
ROUTE       BULLPEN  LINK=BULLPEN
```
3. Issue `SMSG RSCS START BULLPEN` and connect from BullPen with **TCP/IP NJE (`VMNET`)**, **Port = `1175`**, **Local Node = `BULLPEN`**, **Remote Node = `VM370CE`**.

---

## 5. VM/ESA and z/VM (RSCS) — Native TCP/IP NJE (`VMNET`)

1. **`PROFILE TCPIP`**:
```text
PORT
  175 TCP RSCS    ; VMNET / NJE over TCP/IP
```
2. **`RSCS CONFIG`**:
```text
LOCAL  ZVM1

LINKDEFINE  BULLPEN  TYPE TCPNJE  ASTART
PARM        BULLPEN  HOST=192.168.1.50  PORT=175
ROUTE       BULLPEN  LINK=BULLPEN
```
3. **Start & Verify**:
```text
SMSG RSCS START BULLPEN
SMSG RSCS QUERY LINKS
```
4. **Send Output from CMS**:
```text
TAG DEV PRT BULLPEN OPERATOR
CP SPOOL PRT TO RSCS
PRINT MYREPORT LISTING
```
Connect BullPen with **Protocol = `TCP/IP NJE (VMNET — Port 175)`**, **Host = `<z/VM IP>`**, **Port = `175`**, **Local Node = `BULLPEN`**, **Remote Node = `ZVM1`**.
