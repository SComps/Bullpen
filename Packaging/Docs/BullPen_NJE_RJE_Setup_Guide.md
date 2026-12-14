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

### Choosing Between NJE and RJE on MVS-TK5

| Feature | **Method 1: TCP/IP NJE via NJE38** *(Recommended for TK5)* | **Method 2: BSC RJE (IBM 3780) via Stock JES2** |
| :--- | :--- | :--- |
| **Protocol in BullPen** | `TCP/IP NJE (VMNET — Port 175)` | `BSC RJE 3780 (Hercules 2703)` |
| **Default TCP Port** | `175` *(or `1175` on Linux without root)* | `3780` |
| **Mainframe Software** | **NJE38** (pre-installed in MVS-TK5) | **Built-in MVS 3.8J JES2** (no add-ons) |
| **Hercules Driver** | `TCPNJE 2703` (SDL Hyperion / Spinhawk) | Standard `2703 ... lnctl=bsc` |
| **Capabilities** | Full peer-to-peer NJE: JCL jobs, SYSOUT with real Job Name/ID/User metadata, TSO `XMIT`/`RECV`, operator commands & messages | Classic RJE workstation: JCL card submission, SYSOUT print return, `/*$...` JES2 console commands |

---

## 2. MVS-TK5 (MVS 3.8J) — Complete Step-by-Step Setup

### Step 0 — Pre-Flight Inspection on Your Live TK5 System
Before editing any files, run these quick read-only checks so you know the **exact** addresses and dataset names in your specific TK5 update (TK5 Update 1 vs. Update 2/3/4):

1. **Find your pre-generated 2703 TP (Teleprocessing) device addresses in MVS**:
   On the MVS operator console (or Hercules console with `/`), type:
   ```text
   D U,TP
   ```
   MVS lists every pre-genned teleprocessing / BSC `2703` device address (CUU) in your IOGEN (commonly in ranges like `0020–002F`, `0040–004F`, `0090–0097`, or `0660–0667`).
   - Pick **one unused `2703` address** that is shown as `OFFLINE` or `ONLINE` (not allocated to a 3270 terminal or TSO). We will call this `<CUU>` below (for example, `0040` for NJE38 or `0020` for JES2 RJE).

2. **Locate your NJE38 datasets in TK5**:
   Log on to TSO as **`HERC01`** (default password `CUL8TR`), open **RPF** (Option `3.4` DSLIST), and search for:
   - **`NJE38`** *(TK5 Update 2+ renamed the NJE38 libraries from `SYS2.NJE38.*` to `NJE38.*`)*
   - **`SYS2.NJE38`** *(TK5 Update 1 / earlier)*
   You should see datasets such as `NJE38.PARMLIB` (or `NJE38.CNTL`), `NJE38.LOADLIB`, and `NJE38.SPOOL`.

3. **Check the NJE38 Started Task Procedure (`SYS2.PROCLIB(NJE38)`)**:
   In RPF, browse **`SYS2.PROCLIB`** and open member **`NJE38`**. Look for the `//CONFIG DD` or `//NJEINIT DD` (or `//PARMLIB DD`) line—that tells you the **exact dataset and member name** that NJE38 reads when you issue `S NJE38`!
   *(Also note the `//STEPLIB DD` dataset name to confirm whether your TK5 uses `NJE38.*` or `SYS2.NJE38.*`.)*

---

### Method 1: Configuring MVS-TK5 with NJE38 + Hercules `TCPNJE` (Recommended)

#### Step 1 — Verify Hercules Supports `TCPNJE`
In your TK5 host folder, check your Hercules version:
```text
hercules --version
```
MVS-TK5 ships with **SDL Hercules Hyperion** (which includes 2703/TCPNJE support). If you run a custom Hercules build, ensure `TCPNJE` / `2703` socket support is compiled in.

#### Step 2 — Configure Hercules (`conf/tk5.cnf`)
Open **`conf/tk5.cnf`** (in your TK5 directory) in a text editor on your PC/Linux host.
1. Search the file for your chosen `<CUU>` (e.g., `0040`) to make sure it is not already assigned to another device.
2. Add the following `TCPNJE` device statement (using `1175` on Linux so you don't need `sudo`, or `175` on Windows/root):

```text
#------------------------------------------------------------------------------
# NJE38 <-> BullPen TCP/IP NJE (VMNET) Link
#------------------------------------------------------------------------------
0040  TCPNJE  2703  lport=1175 rhost=127.0.0.1 rport=1175 lnode=TK5 rnode=BULLPEN dial=IN
```

**What every parameter in `conf/tk5.cnf` means:**
- **`0040`**: The 4-digit hex channel unit address (`<CUU>`) that **must** match both `D U,TP` in MVS and `LINE` / `UNIT` in NJE38.
- **`TCPNJE 2703`**: Tells Hercules to emulate an IBM 2703 communications adapter on the MVS side while speaking **VMNET TCP/IP NJE** (`OPEN`/`ACK`/`TTB`/`TTR`) on the TCP socket side.
- **`lport=1175`**: The TCP port Hercules listens on for BullPen to connect to. *(Use `175` for standard VMNET port on Windows, or `1175` on Linux to avoid requiring root privileges.)*
- **`rhost=127.0.0.1`** / **`rport=1175`**: Remote host/port if TK5 initiates an outbound dial (`dial=INOUT` or `dial=OUT`). If BullPen is on another machine on your LAN, put BullPen's LAN IP here.
- **`lnode=TK5`**: Your TK5 mainframe's NJE node name (1–8 uppercase characters).
- **`rnode=BULLPEN`**: BullPen's NJE node name (1–8 uppercase characters).
- **`dial=IN`**: Hercules listens passively on `lport` and waits for BullPen to connect.

> **Important:** After editing `conf/tk5.cnf`, **shut down MVS cleanly and restart Hercules** so Hercules loads the new `0040` device. On the Hercules console, verify it exists with:
> ```text
> devlist 0040
> ```

#### Step 3 — Configure the NJE38 Parameter Member in TK5
Log on to TSO as `HERC01`, open RPF, and edit the configuration member referenced by `SYS2.PROCLIB(NJE38)` (typically **`NJE38.PARMLIB(CONFIG)`** or **`NJE38.CNTL(CONFIG)`** / **`NJEINIT`**).

Add (or verify) the `LOCAL`, `NODE`, `LINE`, `LINK`, and `ROUTE` definitions so that:
- Your local TK5 node is named **`TK5`** (matching `lnode=TK5` in `tk5.cnf`)
- The remote BullPen node is named **`BULLPEN`** (matching `rnode=BULLPEN` in `tk5.cnf`)
- The communication line points to device **`040`** (the 3-digit hex address matching `0040` in `tk5.cnf`)

```text
***********************************************************************
* NJE38 CONFIGURATION FOR MVS-TK5 <-> BULLPEN NJE/RJE STATION         *
***********************************************************************
*
* 1. Local MVS-TK5 Node Identity
  LOCAL  TK5  DEFUSER=HERC01
*
* 2. Remote Partner Node (BullPen)
  NODE   NAME=BULLPEN,LOCAL=NO
*
* 3. Telecommunication Line bound to Hercules 2703/TCPNJE CUU 0040
  LINE   NUMBER=1,TYPE=BSC,UNIT=040,BUFSIZE=4096
*
* 4. NJE Link tying Line 1 to the BULLPEN partner node
  LINK   NAME=BULLPEN,NODE=BULLPEN,LINE=1,TYPE=VMNET,AUTO=YES
*
* 5. Routing Table Entry
  ROUTE  DEST=BULLPEN,VIA=BULLPEN
```

> **Tip for TK5 users:** Inspect the existing sample lines already inside your TK5 `NJE38.PARMLIB` member first! Bob Polmanter's NJE38 distribution ships with commented examples matching the exact keyword format of your installed NJE38 release (e.g., `LINK` / `LINE` / `TYPE=VMNET` or `TYPE=BSC`, `BUFSIZE=4096`, `LOCAL` / `DEFUSER=`). Follow the exact column alignment and statement syntax shown in your existing member.

#### Step 4 — Verify APF Authorization & RAKF (TK5 Security)
MVS-TK5 runs **RAKF** (a RACF-compatible security package) and enforces **APF authorization** for privileged subsystems like NJE38:
- **APF List**: Verify `NJE38.LOADLIB` (or `SYS2.NJE38.LOADLIB`) is listed in `SYS1.PARMLIB(IEAAPF00)` (TK5 ships with this already configured).
- **RAKF**: Started task `NJE38` runs under the system STC user. If you see an `ICH408I` message on the console when starting `NJE38`, check `SYS1.SECURE.CNTL(USERS)` / `PROFILES` to ensure `NJE38` has access to `NJE38.*` datasets.

#### Step 5 — Start NJE38 & Vary the Line Online on the MVS Console
On the MVS operator console:
1. Ensure MVS sees device `040` online:
   ```text
   V 040,ONLINE
   D U,,,040,1
   ```
2. Start the NJE38 subsystem (if not already running):
   ```text
   S NJE38
   ```
   *(If NJE38 was already running before you edited its config member, restart it with `P NJE38` followed by `S NJE38`.)*
3. Activate the `BULLPEN` link and check status:
   ```text
   F NJE38,START BULLPEN
   F NJE38,QUERY LINKS
   ```
   You should see link `BULLPEN` in a **`WAIT`** or **`LISTEN`** state ready for BullPen to connect.

*(Optional: To start NJE38 automatically every time you IPL TK5, add `COM='S NJE38'` to **`SYS1.PARMLIB(COMMND00)`**.)*

#### Step 6 — Connect from BullPen's IBM NJE/RJE Communications Station
1. In BullPen, press **`M`** → place an **IBM NJE/RJE Communications Station** in your room.
2. Walk up to it and press **`E`** (or Click) to open the 2D Console window (or **`T` / Right-Click** for direct 3D screen focus!).
3. Enter these exact settings in the top bar:
   - **Protocol**: `TCP/IP NJE (VMNET — Port 175)`
   - **Host**: `127.0.0.1` *(or the IP address of the PC running Hercules)*
   - **Port**: `1175` *(must match `lport=` in `conf/tk5.cnf`)*
   - **Local Node / RMT#**: `BULLPEN` *(must match `rnode=` in `conf/tk5.cnf` and `NODE`/`LINK` in NJE38)*
   - **Remote Node**: `TK5` *(must match `lnode=` in `conf/tk5.cnf` and `LOCAL` in NJE38)*
   - **Password**: *(leave blank unless you configured a link password in NJE38)*
4. Click **Connect Link** (or type `CONNECT` on the 3D CRT screen).
   - Watch the **IBM 3865 Modem** LEDs on the left of the desk: **CAR (Green)** and **SYN (Cyan)** light up, while **TX/RX (Amber)** blink during the `OPEN` → `ACK` → `NCC 'I'` handshake!
   - The 3D CRT header changes to **`LINK: ONLINE`**.

#### Step 7 — End-to-End Verification Tests on TK5
1. **Submit a Batch JCL Job from BullPen to TK5**:
   In the **Submit Job (Card Hopper)** tab, click **Sample JCL** (or load a deck you punched on the **IBM 029 Keypunch** from `CardDecks/`), add `/*ROUTE PRINT BULLPEN`, and click **Transmit Job**:
   ```jcl
   //BPTK5NJE JOB (001),'BULLPEN NJE TEST',CLASS=A,MSGCLASS=A,
   //         MSGLEVEL=(1,1)
   /*ROUTE PRINT BULLPEN
   //STEP1    EXEC PGM=IEBGENER
   //SYSPRINT DD SYSOUT=A
   //SYSIN    DD DUMMY
   //SYSUT2   DD SYSOUT=A
   //SYSUT1   DD *
   HELLO FROM BULLPEN NJE/RJE STATION ON MVS-TK5!
   /*
   //
   ```
   When TK5 finishes the job, NJE38 routes the SYSOUT back to `BULLPEN`. The **IBM Proprinter XL** on the right side of the desk will animate and print, and an **IBM Plex Mono Greenbar PDF** will appear in **Received SYSOUT → Open Greenbar PDF**!

2. **Send a Dataset or Message from TK5 TSO to BullPen**:
   From a 3270 terminal logged into TSO (`HERC01`), test `TRANSMIT` (`XMIT`):
   ```text
   XMIT BULLPEN.OPERATOR DA('HERC01.TEST.CNTL')
   ```

---

### Method 2: Stock MVS-TK5 JES2 — BSC RJE (IBM 3780 via Hercules `2703`, No NJE38 Required)
*If you prefer not to configure NJE38, stock MVS 3.8J JES2 speaks IBM 3780 Binary Synchronous (BSC) RJE natively.*

#### Step 1 — Configure Hercules (`conf/tk5.cnf`)
Pick an unused `2703` CUU from `D U,TP` (e.g., `0020`) and add to **`conf/tk5.cnf`**:
```text
# IBM 2703 Binary Synchronous (BSC) RJE line for BullPen 3780 Station
0020  2703  lport=3780 dial=in lnctl=bsc
```
Restart Hercules and verify with `devlist 0020`.

#### Step 2 — Configure JES2 (`SYS1.PARMLIB(JES2PARM)`)
In RPF, inspect **`SYS1.PARMLIB(JES2PARM)`** (check if `LINE1` and `RMT1` already exist—TK5 often includes starter `LINE`/`RMT` entries!). Ensure you have:
```text
LINE1    UNIT=020,TRANSPAR=YES,EBCDIC,FDUPLEX=NO
RMT1     3780,LINE=1,NUMPRT=1,NUMPUN=0,NUMRDR=1,COMPRESS=YES,
         CONS=YES,MULTILV=NO,SETUPMSG=NO,WAITIME=10
R1.PR1   START,CLASS=A,PRWIDTH=132,FCBLOAD=NO
R1.RD1   START,CLASS=A,PRTDEST=R1,PUNDEST=R1
```
*(If you modify `JES2PARM`, re-IPL TK5 so JES2 reads the updated member.)*

#### Step 3 — Start the Line & Remote on the MVS Console
```text
V 020,ONLINE
$SLINE1
$SRMT1
$DU,LINE1
```

#### Step 4 — Connect from BullPen
1. **Protocol**: `BSC RJE 3780 (Hercules 2703)`
2. **Host**: `127.0.0.1`, **Port**: `3780`
3. **Local Node / RMT#**: `REMOTE1`, **Password**: *(blank unless set in `JES2PARM`)*
4. Click **Connect Link** — BullPen dials the `2703`, exchanges `ENQ` / `ACK0`, and sends `/*SIGNON REMOTE1`.
5. Submit a test JCL job with `/*ROUTE PRINT RMT1`:
```jcl
//BPRJE01  JOB (001),'BULLPEN RJE TEST',CLASS=A,MSGCLASS=A
/*ROUTE PRINT RMT1
//STEP1    EXEC PGM=IEBGENER
//SYSPRINT DD SYSOUT=A
//SYSIN    DD DUMMY
//SYSUT2   DD SYSOUT=A
//SYSUT1   DD *
HELLO FROM BULLPEN 3780 RJE STATION ON MVS-TK5!
/*
//
```

---

### TK5 Troubleshooting Quick Reference

| Symptom | Most Likely Cause | Fix |
| :--- | :--- | :--- |
| Hercules error `HHC01463E` / `device type TCPNJE unknown` | Hercules build lacks `TCPNJE` module | Use SDL Hercules Hyperion (shipped with TK5) or switch to **Method 2 (BSC RJE `2703 lnctl=bsc`)** |
| MVS says `IEE313I 040 UNIT REF. INVALID` on `V 040,ONLINE` | CUU `040` is not defined as a `2703` in TK5's MVS IOGEN | Run `D U,TP` on the MVS console and pick a CUU that actually appears in the TP list |
| BullPen gets `OPEN rejected (NAK)` | `lnode`/`rnode` mismatch or NJE38 link not started | Ensure `lnode=TK5` / `rnode=BULLPEN` in `tk5.cnf` match NJE38 `LOCAL`/`NODE` and BullPen `Remote Node`/`Local Node` (all UPPERCASE, <=8 chars), and run `F NJE38,START BULLPEN` |
| BullPen connects to `2703` (`3780`) but times out waiting for `ACK0` | Missing `lnctl=bsc` or JES2 line not started | Verify `0020 2703 lport=3780 dial=in lnctl=bsc` in `tk5.cnf`, then run `V 020,ONLINE`, `$SLINE1`, `$SRMT1` on MVS console |
| `ICH408I` security error on `S NJE38` | RAKF permissions on `NJE38.*` datasets | Check `SYS1.SECURE.CNTL` RAKF profiles for STC `NJE38` |
| Linux Hercules refuses to bind `lport=175` | Ports < 1024 require root on Linux | Change `lport=1175` in `conf/tk5.cnf` and set **Port = `1175`** in BullPen |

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
