# BullPen IBM NJE / RJE Workstation Setup Guide
### MVS 3.8J (TK4- / TK5), MVS/ESA – z/OS, VM/370 CE, and VM/ESA – z/VM

---

## 1. Overview & Protocol Selection

The **IBM NJE/RJE Communications Station** in BullPen provides an operator desk with:
- A communications controller / modem unit with live **CARRIER / SYNC / TX / RX** LEDs
- A compact desktop card hopper (reads `.jcl` / `.txt` decks from `UserData/Profiles/<Profile>/CardDecks/`, including decks punched on the **IBM 029 Keypunch**)
- A dedicated **tabletop greenbar SYSOUT printer** that automatically renders every received job into an **IBM Plex Mono Greenbar PDF** under `UserData/Profiles/<Profile>/PrintOutput/NJE_RJE/`
- A live **Console & Messages** tab for JES2 (`$DN`, `$DA`) and RSCS (`Q SYSTEM`) commands

BullPen speaks **both** major mainframe batch-networking wire protocols:

| Protocol in BullPen | Default Port | Best For | Mainframe Add-Ons Needed? |
| :--- | :---: | :--- | :--- |
| **TCP/IP NJE (`VMNET`)** | `175` | **z/OS JES2**, **z/VM RSCS**, **MVS 3.8J + NJE38**, **VM/370 CE + RSCS TCPNJE** | Native on z/OS & z/VM; requires **NJE38** on MVS 3.8J or **TCPNJE** on VM/370 |
| **BSC RJE (`IBM 3780`)** | `3780` *(Hercules `2703`)* | **Stock unmodified MVS 3.8J (TK4-/TK5)** and **stock VM/370 CE** | **None** — works with stock JES2 & RSCS over Hercules `2703` `dial=in` |

---

## 2. MVS 3.8J (TK4- / TK5 on Hercules)

### Option A: Stock MVS 3.8J JES2 — BSC RJE (IBM 3780 via Hercules `2703`)
*No MVS add-ons required. Uses the built-in JES2 RJE support over an emulated IBM 2703 Bisync line.*

#### Step 1 — Hercules Configuration (`hercules.cnf`)
Add a `2703` BSC dial-in line on a free unit address (matching your MVS IOGEN, commonly `0020`–`002F` or `0400` in TK4-/TK5):
```text
# IBM 2703 Binary Synchronous (BSC) RJE line for BullPen 3780 Station
0020  2703  lport=3780 dial=in lnctl=bsc
```
*(Verify the exact 2703 device address in your TK4-/TK5 `conf/tk4-.cnf` or `conf/tk5.cnf`; if `0020` is already defined as a 2703, simply set `lport=3780 dial=in lnctl=bsc` on that line.)*

#### Step 2 — JES2 Initialization (`SYS1.PARMLIB(JES2PARM)`)
Ensure a matching BSC `LINE` and `3780` `RMT` (Remote Workstation) definition exist:
```text
LINE1    UNIT=020,TRANSPAR=YES,EBCDIC,FDUPLEX=NO
RMT1     3780,LINE=1,NUMPRT=1,NUMPUN=0,NUMRDR=1,COMPRESS=YES,
         CONS=YES,MULTILV=NO,SETUPMSG=NO,WAITIME=10
R1.PR1   START,CLASS=A,PRWIDTH=132,FCBLOAD=NO
R1.RD1   START,CLASS=A,PRTDEST=R1,PUNDEST=R1
```
*(If you modify `JES2PARM`, re-IPL MVS or cold/warm-start JES2.)*

#### Step 3 — Start the Line on the MVS Operator Console
```text
$SLINE1
$SRMT1
$DU,LINE1
```

#### Step 4 — Connect from BullPen
1. Place an **IBM NJE/RJE Communications Station** in your room and open it (`E` or Click).
2. Set **Protocol** = `BSC RJE 3780 (Hercules 2703)`
3. Set **Host** = `127.0.0.1` (or your Hercules IP), **Port** = `3780`
4. Set **Local Node / RMT#** = `REMOTE1`, **Password** = *(blank unless configured in `JES2PARM`)*
5. Click **Connect Link**. BullPen sends `ENQ` -> `/*SIGNON REMOTE1` -> `EOT`.
6. Submit a test JCL job with `/*ROUTE PRINT RMT1` (or `DEST=RMT1` on `SYSOUT=A`):
```jcl
//BPRJE01  JOB (001),'BULLPEN RJE TEST',CLASS=A,MSGCLASS=A
/*ROUTE PRINT RMT1
//STEP1    EXEC PGM=IEBGENER
//SYSPRINT DD SYSOUT=A
//SYSIN    DD DUMMY
//SYSUT2   DD SYSOUT=A
//SYSUT1   DD *
HELLO FROM BULLPEN 3780 RJE STATION ON MVS 3.8J!
/*
//
```
The SYSOUT automatically prints on the tabletop greenbar printer and saves a greenbar PDF!

---

### Option B: MVS 3.8J + NJE38 — TCP/IP NJE (`VMNET`, Port `175`)
*Stock MVS 3.8J JES2 predates NJE. Installing **NJE38** (by Bob Polmanter) adds full peer-to-peer NJE, `TRANSMIT`/`RECEIVE`, and job/SYSOUT routing.*

#### Step 1 — Hercules Configuration (SDL Hyperion)
Define a `3088` CTCA / `TCPNJE` device pair (or `2703` BSC link) according to your NJE38 installation:
```text
# Example SDL Hercules Hyperion TCPNJE link (listens on TCP port 175)
0400  TCPNJE  175  127.0.0.1:175
```
*(Consult your NJE38 `hercules.cnf` sample for the exact CUU address configured in your NJE38 `NJELINKS` member.)*

#### Step 2 — NJE38 Configuration (`NJE38.PARMLIB(NJELINKS)`)
Define your local MVS 3.8J node and the `BULLPEN` partner node:
```text
LOCAL  MVS38J
LINK   BULLPEN  TYPE=TCPNJE  DEV=400  HOST=127.0.0.1  PORT=175  AUTO=YES
ROUTE  BULLPEN  LINK=BULLPEN
```

#### Step 3 — Start NJE38 on MVS 3.8J
```text
S NJE38
F NJE38,START BULLPEN
F NJE38,QUERY LINKS
```

#### Step 4 — Connect from BullPen
1. Set **Protocol** = `TCP/IP NJE (VMNET — Port 175)`
2. **Host** = `127.0.0.1`, **Port** = `175`
3. **Local Node** = `BULLPEN`, **Remote Node** = `MVS38J`
4. Click **Connect Link**, then submit JCL or send `/*ROUTE PRINT BULLPEN` output back to BullPen!

---

## 3. MVS/ESA, OS/390, and z/OS (JES2)

Modern MVS/z/OS JES2 includes **native TCP/IP NJE (`VMNET`, Port `175`)** with zero external bridges required.

### Step 1 — Prerequisites
- Active **z/OS Communications Server (TCP/IP)** stack.
- Port `175` allowed through host firewall / z/OS TCPIP `PORT` reservation:
```text
175 TCP JES2    ; NJE over TCP/IP (VMNET)
```
*(If using AT-TLS on port `2252`, configure a non-TLS port `175` socket for cleartext LAN/lab connections or terminate TLS via a local stunnel proxy.)*

### Step 2 — JES2 Initialization Deck (`JES2PARM`)
Add (or define dynamically via `$ADD`) the local node, `BULLPEN` partner node, `NETSRV`, `SOCKET`, and TCP `LINE`:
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
On the z/OS operator console (or SDSF):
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
4. Click **Connect Link** -> verify `NJE Online (BULLPEN <-> ZOS1)`.
5. Test operator command in the **Console & Messages** tab: `$DN` or `$DA`.
6. Submit a JCL job routing SYSOUT back to `BULLPEN`:
```jcl
//BPZOSTST JOB (ACCT),'BULLPEN ZOS NJE',CLASS=A,MSGCLASS=A
/*ROUTE PRINT BULLPEN.USER1
//STEP1    EXEC PGM=IEBGENER
//SYSPRINT DD SYSOUT=A
//SYSIN    DD DUMMY
//SYSUT2   DD SYSOUT=A
//SYSUT1   DD *
HELLO FROM Z/OS JES2 OVER TCP/IP NJE!
/*
//
```

---

## 4. VM/370 CE (SixPack / Hercules) — RSCS

On VM, **RSCS** (*Remote Spooling Communications Subsystem*) runs in the `RSCS` service virtual machine and handles both RJE and NJE.

### Option A: Stock VM/370 RSCS — BSC RJE (`2703` / `3780`)
#### Step 1 — Hercules Configuration (`hercules.cnf`)
```text
# Dedicated 2703 BSC line for VM/370 RSCS RJE
0020  2703  lport=3780 dial=in lnctl=bsc
```
Attach `0020` to the `RSCS` virtual machine in `USER DIRECT` (or dynamically via `CP ATTACH 020 RSCS 020`):
```text
USER RSCS RSCS 1M 2M G
  DEDICATE 020 020
```

#### Step 2 — `RSCS CONFIG` (on `RSCS 191` minidisk)
```text
LOCAL  VM370CE
LINKDEFINE  REMOTE1  TYPE 3780  LINE 020  CLASS *
```

#### Step 3 — Start RSCS & the Link
```text
AUTOLOG RSCS
SMSG RSCS START REMOTE1
SMSG RSCS QUERY LINKS
```

#### Step 4 — Send Print Output from CMS to BullPen
From any CMS user (`MAINT`, `CMSUSER`, etc.):
```text
CP SPOOL PRT TO RSCS
TAG DEV PRT REMOTE1
PRINT PROFILE EXEC
```
Then connect BullPen using **Protocol = `BSC RJE 3780 (Hercules 2703)`**, **Host = `127.0.0.1`**, **Port = `3780`**, **Local Node / RMT# = `REMOTE1`**.

---

### Option B: VM/370 CE + RSCS `TCPNJE`
If your VM/370 CE image has the community **RSCS TCPNJE** driver + **SDL Hercules Hyperion**:
1. Define a `TCPNJE` device in `hercules.cnf` (e.g. `0400 TCPNJE 175`) and `DEDICATE 400 400` to `RSCS`.
2. In `RSCS CONFIG`:
```text
LOCAL  VM370CE
LINKDEFINE  BULLPEN  TYPE TCPNJE  LINE 400  CLASS *
PARM        BULLPEN  HOST=127.0.0.1  PORT=175
ROUTE       BULLPEN  LINK=BULLPEN
```
3. Start the link: `SMSG RSCS START BULLPEN` and connect from BullPen with **TCP/IP NJE (`VMNET`, Port `175`)**, **Local Node = `BULLPEN`**, **Remote Node = `VM370CE`**.

---

## 5. VM/ESA and z/VM (RSCS) — Native TCP/IP NJE (`VMNET`)

Modern z/VM RSCS natively supports `TYPE TCPNJE` over the z/VM TCP/IP stack on port `175`.

### Step 1 — z/VM `PROFILE TCPIP`
Ensure port `175` is reserved for `RSCS`:
```text
PORT
  175 TCP RSCS    ; VMNET / NJE over TCP/IP
```

### Step 2 — `RSCS CONFIG`
```text
LOCAL  ZVM1

LINKDEFINE  BULLPEN  TYPE TCPNJE  ASTART
PARM        BULLPEN  HOST=192.168.1.50  PORT=175
ROUTE       BULLPEN  LINK=BULLPEN
```
*(Or omit `HOST=` to accept inbound connections from any IP matching node name `BULLPEN`.)*

### Step 3 — Start & Verify on z/VM
```text
SMSG RSCS START BULLPEN
SMSG RSCS QUERY LINKS
```

### Step 4 — Send Files / Print Output to BullPen from CMS
```text
TAG DEV PRT BULLPEN OPERATOR
CP SPOOL PRT TO RSCS
PRINT MYREPORT LISTING
```
Or send a punch/reader file:
```text
SENDFILE MYJOB JCL A TO OPERATOR AT BULLPEN
```
In BullPen, connect with **Protocol = `TCP/IP NJE (VMNET — Port 175)`**, **Host = `<z/VM IP>`**, **Port = `175`**, **Local Node = `BULLPEN`**, **Remote Node = `ZVM1`**.

---

## 6. Troubleshooting Checklist

- **NJE `OPEN` rejected (`NAK`)**:
  - Verify **Local Node** and **Remote Node** names match **exactly** (1–8 uppercase alphanumeric characters, no spaces) between BullPen and JES2 `NODE(n)` / RSCS `LOCAL` & `LINKDEFINE`.
  - On z/OS, confirm `$S NETSRV(1)` and `$S LINE(1)` are both active (`$D NETSRV(1)`).
- **BSC 3780 connects to Hercules `2703` but gets no `ACK0`**:
  - Verify the Hercules `2703` line uses `dial=in lnctl=bsc` (not `lnctl=ibm1` or `tty`).
  - On MVS 3.8J, run `$SLINE1` and `$SRMT1` on the console and verify `UNIT=` matches the Hercules CUU.
  - On VM/370, verify the `2703` address is `ATTACH`ed/`DEDICATE`d to `RSCS` and `SMSG RSCS START REMOTE1` has been issued.
- **No Greenbar PDF generated**:
  - Check `UserData/Profiles/<ActiveProfile>/PrintOutput/NJE_RJE/` (or click **Open Output Folder** in the **Received SYSOUT** tab).
  - Ensure your JCL routes SYSOUT back to the BullPen node/remote (`/*ROUTE PRINT BULLPEN` or `/*ROUTE PRINT RMT1`).
- **Firewall / Port 175**:
  - On Linux hosts running Hercules, binding port `175` requires either root/CAP_NET_BIND_SERVICE or using an unprivileged port like `1175` in both `hercules.cnf` and BullPen's **Port** field.
