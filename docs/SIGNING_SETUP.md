# Signing Terrain Builder: what to do, in plain steps

English first, French below (*Français*, further down).

**What this page is for.** Terrain Builder's program files are not signed unless the person who builds the package has a code-signing certificate. This page tells that person (the owner) how to get a signed package **without being an expert**, which route is practical for whom, what to click, what you will see at the end, and, in plain words, what has been tested and what has not.

## 0. The short answer

Your goal is that someone who receives Terrain Builder on a Windows computer does not meet a warning and does not have to change anything. Three things decide that. Only the first two are in your hands.

1. **The program files must be signed with a certificate that Windows trusts** (one issued by a public certificate authority, or by Microsoft's Artifact Signing). Without it, Smart App Control and App Control for Business refuse the files, and Windows shows "unknown publisher". This page is about getting that.
2. **The file must reach the person in a way that Windows does not mark as "from the internet" with a question attached.** A zip that is downloaded in a browser is marked; Windows may then ask, or SmartScreen may show "Windows protected your PC". Installing through Rhino's Package Manager, or a zip that was unblocked before it was extracted, avoids most of that (`docs/START_HERE.md`, part 4.6).
3. **Windows has to know the publisher.** SmartScreen keeps a reputation for each publisher and for each file. Even a correctly signed file from a publisher that is new can still get a "Windows protected your PC" question at first. Nobody can promise how long that lasts: it is Microsoft's decision and no setting in this project changes it.

So "never triggers anything on anyone's Windows computer" is **not a promise this project can make**. A publicly trusted signature is the necessary step and the only one in your hands; the test of steps CO-96 and CO-20 to CO-23 of `docs/RHINO_VERIFICATION.md` is how you find out what really happens on a given computer.

## 1. What signing does, and what nobody can promise

- A *signature* is a seal on each program file (`TerrainBuilder.rhp`, `TerrainBuilder.Gh.gha`, the `Terra*.dll` libraries, `terra.exe`) that says who made it and that it has not been changed since.
- **Signing with a publicly trusted certificate is what lets Smart App Control and App Control for Business (the Windows features that only run trusted programs) allow the files.** Without a signature, such a computer refuses them (see `docs/APP_CONTROL.md`).
- **What cannot be known from here:** whether *a particular organisation's* policy trusts *a particular publisher*. A policy is the decision of the people who run that computer. A signature from a public certificate authority is the usual way to be accepted; it is not a promise. The one sure answer is the test in step CO-96 and steps CO-20 to CO-23 of `docs/RHINO_VERIFICATION.md` on the computer in question.
- **A self-signed certificate is not trusted by any App Control or Smart App Control policy; it exists only to test that the commands work.**

## 2. Which certificate to get

| Choice | What it is | Good to know |
|---|---|---|
| **A. Microsoft Artifact Signing** (formerly Trusted Signing) | A Microsoft cloud service in Azure: it keeps the key, you send files to be signed. Certificates last only a few days and are renewed by the service; the timestamp keeps old signatures valid. | The key never leaves Microsoft. You need an Azure subscription and an identity check by Microsoft. **Who may use the service (companies, individuals, which countries) has changed more than once and still changes: read Microsoft's current page before you plan on it, and do not buy anything on the strength of this paragraph.** Cost, as we read it: about ten US dollars a month for the basic level (approximate; not verified by the authors; prices change). |
| **B. A code-signing certificate from a public certificate authority** (DigiCert, Sectigo, SSL.com, GlobalSign ...) | An "OV" (organisation) or "EV" (extended) certificate bought for a person or company, after an identity check that takes days or weeks. | Since 2023 the authorities must keep the private key on a hardware token or in their cloud service, so you usually do **not** receive a file you can copy into a build. Ask for their **cloud signing** option (DigiCert KeyLocker / ONE, SSL.com eSigner and similar) and use route `cloud` below, or an Azure Key Vault with a hardware module and route `azure-keyvault`. Cost, approximate and not verified: a few hundred US dollars a year for OV, more for EV, cloud signing sometimes extra. |
| **C. Your organisation's own certificate authority** | A certificate from the company's IT. | Right for an installation inside that company: IT adds your signer to its App Control policy. Not trusted anywhere else. |
| **D. A self-signed certificate** | One you make yourself in a minute. | **Trusted by nobody.** Only for testing that the commands work. |

SignPath (a signing service that is free for open-source projects and paid otherwise) is also supported by jsign (`SIGNPATH` key store type). Terrain Builder's licence is not chosen yet, so it is not open source, and we have not tried it: if you want it, use route `cloud`.

If you are an individual and not a company: Microsoft's service, a public authority's individual validation, or a company you set up are the three ways. Which one is open to you depends on your country; this page cannot tell.

## 3. Which route is practical for whom

| You are | Use | Why |
|---|---|---|
| Anyone with a web browser and a GitHub account (the project is already on GitHub) | **Route A, GitHub (section 4)** | Nothing to install. The workflow installs everything it needs on GitHub's computers, builds, signs, checks the result on a real Windows machine and leaves you the files. |
| Someone who works with an assistant (Claude) that builds the package for them | **Route B (section 5)** | You give the assistant a signing token through a secure form; nothing is typed into a chat. Limited to services that take a static token (see the limits there). |
| Someone comfortable with a command line on their own Windows PC | **Route C (section 6)** | `scripts\package.ps1` checks the programs it needs and starts the build. Never run on Windows by its authors. |

## 4. Route A (recommended): the GitHub workflow, only a browser

`.github/workflows/release.yml` is a recipe that GitHub follows on its own computers when you press a button. You never need to install anything.

### 4.1 Once: create the secrets and variables

On the repository's page: **Settings** (top bar) > **Secrets and variables** (left) > **Actions**. There are two tabs there.
- **Secrets** (for passwords and tokens: you can add them and replace them, nobody can read them back): button **New repository secret**, type the *Name* exactly as written below, paste the *Secret*, press **Add secret**.
- **Variables** (for names and addresses that are not secret): tab **Variables**, button **New repository variable**.

Then choose the route with the variable **`SIGN_ROUTE`** (if you set nothing, it is `pfx`). Everything else depends on the route:

| `SIGN_ROUTE` | What it is | Secrets to create | Variables to create |
|---|---|---|---|
| `pfx` | A certificate **file** (.pfx or .p12) with its password. Also what to use for a first test with a self-signed certificate. Runs on Linux (jsign). | `TERRA_SIGN_PFX_BASE64` (the file written as base64, see 4.2), `TERRA_SIGN_STOREPASS` (its password). Optional: `TERRA_SIGN_ALIAS`, `TERRA_SIGN_KEYPASS`, `TERRA_SIGN_CERTFILE_BASE64` (a certificate chain file, .p7b) | none |
| `artifact-signing` | Microsoft Artifact Signing, through jsign (`TRUSTEDSIGNING`). Runs on Linux. | `AZURE_TENANT_ID`, `AZURE_CLIENT_ID`, `AZURE_CLIENT_SECRET` (an "app registration" that has the signer role on your certificate profile, see 4.3) | `ARTIFACT_SIGNING_ENDPOINT` (for example `weu.codesigning.azure.net`: the region of your account), `ARTIFACT_SIGNING_ACCOUNT`, `ARTIFACT_SIGNING_PROFILE` |
| `azure-keyvault` | A certificate whose key is in an Azure Key Vault (for example one a certificate authority issued into a vault with a hardware module). Runs on Linux. | the same three `AZURE_*` secrets (the app needs the roles *Key Vault Crypto User* and *Key Vault Certificate User* on the vault) | `KEYVAULT_NAME`, `KEYVAULT_CERTIFICATE` |
| `cloud` | Any other service jsign knows (DigiCert ONE / KeyLocker, SSL.com eSigner, Google Cloud KMS, AWS KMS, SignPath ...). Runs on Linux. | `TERRA_SIGN_STOREPASS` (what jsign calls the key store password: see 4.4 for the exact text of each service), optional `TERRA_SIGN_KEYPASS`, `TERRA_SIGN_ALIAS`, `TERRA_SIGN_CERTFILE_BASE64`, `TERRA_SIGN_CLIENT_P12_BASE64` (DigiCert ONE: the client certificate file as base64) | `TERRA_SIGN_STORETYPE` (the jsign name of the service), optional `TERRA_SIGN_KEYSTORE`, `TERRA_SIGN_ALIAS` |
| `signtool` | Microsoft's `signtool` with a certificate file, on a **Windows** computer of GitHub. Never run. | `TERRA_SIGN_PFX_BASE64`, `TERRA_SIGN_PFX_PASSWORD` | none |
| `sign-tool` | Microsoft's `sign` tool with Artifact Signing, on a **Windows** computer of GitHub. Never run. | the three `AZURE_*` secrets | `ARTIFACT_SIGNING_ENDPOINT` (with `https://`), `ARTIFACT_SIGNING_ACCOUNT`, `ARTIFACT_SIGNING_PROFILE` |

Variables you may add whatever the route: `MANIFEST_URL` (the address of your project page, `https://...`; if you set nothing the page of the repository on github.com is used), `TERRA_SIGN_TIMESTAMP_URL` (a different timestamp server; the default is `http://timestamp.digicert.com`, and Microsoft's own `http://timestamp.acs.microsoft.com` for the two Artifact Signing routes), and `ALLOW_UNTRUSTED_SIGNATURE` = `true` **only** while you test with a self-signed certificate (otherwise the Windows check refuses a signature that Windows does not trust, which is the point).

### 4.2 Making the certificate file into a secret (route `pfx`, `signtool`)

On Windows, in PowerShell (replace the path), copy the file as text to the clipboard, then paste it in the secret box:

```
[Convert]::ToBase64String([IO.File]::ReadAllBytes("C:\keys\certificate.pfx")) | Set-Clipboard
```
On a Mac or Linux: `base64 -w0 certificate.pfx` (Linux) or `base64 -i certificate.pfx | tr -d '\n'` (Mac). The secret is stored by GitHub; the build writes it to a temporary file that is deleted at the end.

### 4.3 Artifact Signing in a few words (route `artifact-signing`)

In the Azure portal: create an *Artifact Signing account* (the region you pick gives the endpoint name), finish the *identity validation* (Microsoft checks who you are; it can take days), create a *certificate profile* of the public-trust kind, then create an *app registration* (Microsoft Entra ID > App registrations), give it a *client secret*, and in the access control (IAM) of the certificate profile give that app the role **Artifact Signing Certificate Profile Signer** (older Microsoft pages and jsign's documentation call it *Trusted Signing Certificate Profile Signer* or *Code Signing Certificate Profile Signer*). The three values you copy are the *Directory (tenant) ID*, the *Application (client) ID* and the secret's *Value*. Menu names change; follow Microsoft's current quickstart for the service. We did not do these steps ourselves.

### 4.4 What the `cloud` route needs, service by service

The jsign documentation (the version this project pins is 7.1) gives these shapes. The text of `TERRA_SIGN_STOREPASS` is written exactly as shown; the workflow hands it to jsign through an environment variable (`env:`), so it is never on a command line.

| Service | `TERRA_SIGN_STORETYPE` | `TERRA_SIGN_STOREPASS` | other |
|---|---|---|---|
| DigiCert ONE / KeyLocker | `DIGICERTONE` | `<api-key>\|signing-client.p12\|<password of that file>` | secret `TERRA_SIGN_CLIENT_P12_BASE64` (the client certificate file, base64: the workflow writes it as `signing-client.p12`); `TERRA_SIGN_ALIAS` = the key pair alias |
| SSL.com eSigner | `ESIGNER` | `<username>\|<password>` | secret `TERRA_SIGN_KEYPASS` = the base64 TOTP secret; `TERRA_SIGN_ALIAS` = the credential id |
| Others (Google Cloud KMS, AWS KMS, HashiCorp Vault, SignPath ...) | the name in jsign's manual | as the manual says | the manual of jsign (https://ebourg.github.io/jsign/) lists the key store, password and alias of each |

None of these services was tried by us: the text above is jsign's documentation, and the generic route is tested only with a PKCS#12 file (section 11).

### 4.5 Every time: press the button

On the repository's page: **Actions** (top bar) > **Release package** (left list) > **Run workflow** (a grey button on the right) > in the box you may type a name for the Release you want, for example `v1.0.2` (leave it empty to only get the files) > the green **Run workflow** button.

### 4.6 What you will see

The page of the run shows three steps, each with a green tick when it passed:
1. **Build, sign and package.** The first lines check that everything you had to set is set; if not, the step stops in a few seconds with a red cross and a sentence that names what is missing (for example *Set the secret TERRA_SIGN_STOREPASS*). Then the signing is tried on a throwaway file, then the package is built and signed, then checked (about as long as a build on any computer: minutes).
2. **Open the package on Windows and read its signatures.** GitHub starts a real Windows computer, unzips the package like a user would, compares the checksums with `Get-FileHash`, starts `terra.exe`, runs `terra package check-folder`, and asks Windows (`Get-AuthenticodeSignature`) about every Terrain Builder program file. **This is the first real answer to whether Windows accepts your signature**, and it appears without you owning a Windows computer. Its summary says how many files Windows does not call *Valid* (with a self-signed certificate: all of them, and the step stops unless you set `ALLOW_UNTRUSTED_SIGNATURE`).
3. **Draft Release** (only when you typed a name, or pushed a tag that starts with `v`). A *draft* Release holds the zip, the `.yak`, the `.rhi` and `SHA256SUMS`. Open the repository's front page, **Releases** on the right: read the draft, then press **Publish release** when you are satisfied. A Release of a private repository can be opened only by people who may see the repository; to give the files to others, download them and send them, or make the repository public.

Without a name, the files are at the bottom of the run's page, under **Artifacts**: `terrain-builder-release`.

If a step fails, click it: the first red line says why. Typical ones: a secret missing (named); *Azure refused the sign-in* (wrong tenant, client or secret, or the app has no signer role); *signing check FAILED* (the signing command, with the tool's own message above it); *Windows ... not Valid* (the certificate is not one Windows trusts).

GitHub's computers are billed by the minute above a free allowance that depends on your plan and that GitHub changes; the page *Settings > Billing* shows it. The Windows computer is billed at a higher rate than Linux. We have not measured how long the run takes on GitHub.

## 5. If an assistant builds the package for you

You may prefer that an assistant (Claude, in a session that has this project) builds the package. The assistant works on a Linux machine, so it uses jsign. The danger is the key: **never paste a password, a token or a certificate into a chat.** The assistant has a secure way: it asks for a *credential* with a form that opens on your screen. What you type in the form is stored for **one host name** (for example `weu.codesigning.azure.net`) and the network proxy of the assistant's environment adds it to requests to that host; the assistant never sees the value, and the value is not in any file of the project.

What this allows, and what it does not:
- It fits a service that accepts a **static token** in a request header. jsign is then told a **placeholder** (`TERRA_SIGN_STOREPASS=placeholder-token`, a text of your choice, not the real one); jsign sends it as its token, and the proxy replaces it with the stored credential for that host. The placeholder reaches the service in the same place as a real token would (checked against a local stand-in, section 11); that the proxy replaces it is a function of the assistant's environment that this project cannot test.
- It does **not** fit what needs more than a header: Microsoft's Artifact Signing wants an Azure access token that lasts about an hour (you would give a new one at the start of each session: `az account get-access-token --resource https://codesigning.azure.net`, then paste it in the form), and a service that needs a client certificate or a login with a one-time code (DigiCert ONE with its client file, SSL.com eSigner) cannot be done by a header alone. For those use route A, where you own the secrets.
- A certificate **file** with a password cannot be given through the form. Use route A or C.

What the assistant does for you: set `TERRA_SIGN_ROUTE=jsign`, `TERRA_SIGN_STORETYPE`, `TERRA_SIGN_KEYSTORE` (the host or the key store name), `TERRA_SIGN_ALIAS`, `TERRA_SIGN_STOREPASS=<placeholder>`, run `scripts/package.sh --check-signing` (the dry run: seconds) and then `scripts/package.sh --release --manifest-url https://<your project page> --require-signed`, and report the result and the files. **This route was designed from the environment's own documentation and could not be run here, because it needs your real credential.** The first run is the test.

## 6. Route C: building on your own Windows PC

What the build really needs (the older version of this page forgot most of it):

| Program | Why | Where from |
|---|---|---|
| **Git for Windows** | it brings `bash` and the small Unix tools the build script uses (not the `bash.exe` of `C:\Windows\System32`, which starts WSL) | https://git-scm.com/download/win |
| **.NET 8 SDK** (not only the Runtime) | it compiles everything, including the net7.0 and net48 layouts of the plug-in | https://dotnet.microsoft.com/download/dotnet/8.0 |
| **Python 3.8 or newer** | a few package steps (the zip, the checksums, the signature check) | https://www.python.org/downloads/ : tick *Add python.exe to PATH*. The `python3` that opens the Microsoft Store is **not** Python and the scripts skip it. |
| internet access to NuGet | the build downloads the libraries it needs, including the Windows runtime of `terra.exe` | nothing to install |
| Java 11 or newer, and jsign | **only** for a jsign route | https://adoptium.net/ and the jar from https://github.com/ebourg/jsign/releases |
| the Windows SDK (`signtool.exe`) | **only** for `TERRA_SIGN_ROUTE=signtool` | https://developer.microsoft.com/windows/downloads/windows-sdk/ |

Not needed: `zip`, `unzip`, `sha256sum`, WSL.

Then, in PowerShell in the folder of the source: `.\scripts\package.ps1` (a developer build, unsigned), `.\scripts\package.ps1 -CheckSigning`, or `.\scripts\package.ps1 -Release -ManifestUrl https://<your project page> -RequireSigned`. The script checks for the programs above, names each one that is missing with its page, and starts `scripts/package.sh` with the bash of Git for Windows. If PowerShell refuses to run scripts: `powershell -ExecutionPolicy Bypass -File .\scripts\package.ps1 ...`.

Signing from your Windows PC, by route (set the variables of section 7 in the same PowerShell window, with `$env:NAME = "value"`):
- `jsign` with a PKCS#12 file or any cloud key store: works in the same way as on GitHub (needs Java). With a **hardware token or smart card** plugged into this PC (jsign key store types `YUBIKEY`, `ETOKEN`, `PKCS11`, `PIV` ...): jsign supports them, on your own computer only (a GitHub computer has no token); the token's PIN is the key store password; not tested here, no token was at hand.
- `signtool` with a certificate **in the Windows store or on a hardware token** (`TERRA_SIGN_THUMBPRINT`) or in a file (`TERRA_SIGN_PFX` and `TERRA_SIGN_PFX_PASSWORD`; signtool takes the password on its command line, which another user of the same computer could read for a moment, so prefer the store). The script finds `signtool.exe` in the Windows SDK folder by itself.
- **WSL is not a route.** `signtool.exe` is a Windows program and cannot open the files of WSL's Linux disk. Inside WSL use `jsign` (it is Java and works there), or Git Bash, or route A.

**Honest limit:** `scripts/package.sh` and `scripts/package.ps1` have been run on Linux only. On Windows (Git Bash) their authors have never seen them run; the places where Git Bash differs (path forms such as `/c/...`, arguments that begin with `/`, the Microsoft Store `python3`) were handled by reading, not by trying.

## 7. The routes of `scripts/sign_binaries.sh` (what the workflow and the assistant use)

`scripts/package.sh` calls `scripts/sign_binaries.sh`, which reads **one** route from environment variables. You may instead set your own `TERRA_SIGN_CMD` (and `TERRA_VERIFY_CMD`), which then replaces what a route would produce (`{file}` stands for the file).

Every route signs with SHA-256 and adds an **RFC 3161 timestamp** (default server `http://timestamp.digicert.com`; change it with `TERRA_SIGN_TIMESTAMP_URL`). The timestamp keeps the signature valid after the certificate expires. `TERRA_SIGN_TIMESTAMP_URL=none` turns it off, for tests without internet only (jsign always timestamps for `TRUSTEDSIGNING`).

**Passwords are never put on a command line** by the jsign route: jsign reads `--storepass env:TERRA_SIGN_STOREPASS` and `--keypass env:TERRA_SIGN_KEYPASS` from the environment itself (a jsign feature since version 4.1), so another user of the same computer cannot read them in the process list. The `signtool` route is the exception (`/p` has no such form): use a certificate in the store (`TERRA_SIGN_THUMBPRINT`) where you can. The Azure routes take their secret from the environment and send it to Azure over HTTPS (`scripts/signing/azure_token.py`).

### `TERRA_SIGN_ROUTE=jsign` (any system with Java: Linux, macOS, Windows, a GitHub runner)

[jsign](https://github.com/ebourg/jsign) signs Windows program files without Windows, with a PKCS#12 file, a hardware key, or a cloud key store. The version this project pins and tested is **7.1** (https://github.com/ebourg/jsign/releases/download/7.1/jsign-7.1.jar, SHA-256 `cfb48b07fdd2ee199bfc9e71d8dccdde67a799c4793602e446c7a101be62b3c4`).
```
TERRA_SIGN_ROUTE=jsign
TERRA_SIGN_JSIGN="java -jar /path/jsign-7.1.jar"
TERRA_SIGN_KEYSTORE=/path/cert.p12      (or the cloud key store name or endpoint)      TERRA_SIGN_STOREPASS=<its password or token>
TERRA_SIGN_STORETYPE=PKCS12 (default; others: AZUREKEYVAULT, TRUSTEDSIGNING, DIGICERTONE, ESIGNER, AWS, GOOGLECLOUD, SIGNPATH, YUBIKEY ...)
optional: TERRA_SIGN_ALIAS, TERRA_SIGN_KEYPASS, TERRA_SIGN_CERTFILE (the certificate chain for a cloud key)
for TRUSTEDSIGNING and AZUREKEYVAULT, instead of a ready token: AZURE_TENANT_ID, AZURE_CLIENT_ID, AZURE_CLIENT_SECRET (the token is fetched for you)
```
The command line is `java -jar jsign-7.1.jar --keystore "$TERRA_SIGN_KEYSTORE" --storetype PKCS12 --storepass env:TERRA_SIGN_STOREPASS --alg SHA-256 --tsaurl http://timestamp.digicert.com --tsmode RFC3161 {file}`. For `TRUSTEDSIGNING` the key store is the endpoint, the alias is `<account>/<certificate profile>` and the password is an Azure access token (jsign's documentation); `scripts/sign_binaries.sh --print` shows the line for your variables.

### `TERRA_SIGN_ROUTE=signtool` (Windows, a certificate file or a certificate in the Windows store)
```
TERRA_SIGN_ROUTE=signtool
TERRA_SIGN_PFX=C:\keys\terrain.pfx          and      TERRA_SIGN_PFX_PASSWORD=...       (a certificate file)
   or  TERRA_SIGN_THUMBPRINT=<the SHA-1 thumbprint of a certificate in the Windows store>   (a token or the store)
```
`"$TERRA_SIGNTOOL" sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 /f "$TERRA_SIGN_PFX" /p "$TERRA_SIGN_PFX_PASSWORD" {file}` and `"$TERRA_SIGNTOOL" verify /pa {file}`; the script looks for `signtool.exe` (`TERRA_SIGNTOOL`, the PATH, then the Windows SDK folder), converts the file paths for Windows when it runs under Git Bash and stops it from rewriting the `/fd`-style arguments. It refuses to run inside WSL, and says why. Never run on Windows.

### `TERRA_SIGN_ROUTE=artifact-signing` (Microsoft Artifact Signing, through the `sign` .NET tool)

A **Windows x64 or ARM64 computer with the .NET 10 SDK or later** (that is what the tool's own package says it needs). Install the tool once: `dotnet tool install --global --prerelease sign`. Then:
```
TERRA_SIGN_ROUTE=artifact-signing
TERRA_SIGN_ARTIFACT_ENDPOINT=https://<region>.codesigning.azure.net
TERRA_SIGN_ARTIFACT_ACCOUNT=<account name>        TERRA_SIGN_ARTIFACT_PROFILE=<certificate profile name>
AZURE_TENANT_ID, AZURE_CLIENT_ID, AZURE_CLIENT_SECRET   (the service account; or run `az login` first)
```
`sign code artifact-signing --artifact-signing-endpoint "$TERRA_SIGN_ARTIFACT_ENDPOINT" --artifact-signing-account "$TERRA_SIGN_ARTIFACT_ACCOUNT" --artifact-signing-certificate-profile "$TERRA_SIGN_ARTIFACT_PROFILE" --file-digest SHA256 --timestamp-url http://timestamp.acs.microsoft.com --timestamp-digest SHA256 {file}`. The option names were read from the published package of the tool (a prerelease, version 0.9.1-beta.26608.1 of 8 December 2026); the tool was **not run** (it is Windows only). Microsoft renamed the service and its options once already: if the dry run says an option is unknown, run `sign code artifact-signing --help` and set `TERRA_SIGN_CMD` yourself. On Linux or in the assistant's environment use the jsign `TRUSTEDSIGNING` route instead.

## 8. Try it before the long build (the dry run)

```
scripts/sign_binaries.sh --print            # shows the two command lines (the secrets stay in their environment variables)
scripts/package.sh --check-signing          # signs a THROWAWAY file with your route and reads it back: seconds, no build
```
`scripts/package.sh` runs the same check first thing, **before** the build that takes minutes. A wrong password, a missing tool, a certificate that is not a code-signing certificate or a timestamp server that cannot be reached stops it there, in plain words (`signing check FAILED: ...`). When it passes it says so and reminds you that this proves the plumbing, not trust.

## 9. Build the release by hand

```
scripts/package.sh --release --manifest-url https://<the address of your project page> --require-signed
```
`--release` refuses to run without a real address: https, a real host name with a dot, not a number, not a name reserved for examples or the computer itself (the address in a developer build, `https://example.invalid/terrain-builder`, is a placeholder and must never be shipped). `--require-signed` makes the package check fail if any Terrain Builder program file is unsigned. A package built with signing differs byte for byte from run to run (each signature carries a time); an unsigned developer build is reproducible.

## 10. How you know it worked, and exactly what is checked

1. The end of the build says `signing: the signing command ran on N file(s); reading each one back showed a signature block that belongs to its content`. What "reading back" checks (`scripts/signing/verify_authenticode.py`): the file has a signature block, the digest in it equals the digest of the file's bytes (so the file was not changed after signing), the signature's own calculation verifies with the public key of the signer's certificate (RSA keys), the certificates in the block are each signed by the next, the certificate has not expired (or the signature carries a timestamp). **What it does not check:** that Windows trusts the certificate (the chain to a trusted root), that the certificate was not revoked, the time inside the timestamp, or that the certificate may sign code. **Only Windows can say those**: `signtool verify /pa <file>`, or `Get-AuthenticodeSignature`, which the GitHub workflow's Windows step runs for you.
2. `terra package check dist/terrain-builder-<version>-rh8_0-any.yak` prints `P13 ... all N program files carry an Authenticode signature (its validity and your policy's trust are not checked here)` (before signing it said `N of N program files are not signed`). `signing.json` inside the package lists each file as `signed`. This reads the files themselves; nothing is "signed" because a script said so.
3. On Windows, right-click `TerrainBuilder.rhp` > *Properties* > *Digital Signatures*: your name and the timestamp; or `signtool verify /pa TerrainBuilder.rhp`; or in PowerShell `Get-AuthenticodeSignature .\TerrainBuilder.rhp` (the status `Valid` is Windows saying it trusts the chain).
4. In Rhino, `TerrainAbout` prints a *Code signing:* line saying how many files carry a signature.
5. On a computer that enforces App Control or has Smart App Control on, repeat steps CO-20 to CO-23 of `docs/RHINO_VERIFICATION.md`, and step CO-96 for what Windows says about a downloaded zip. **That is the only answer to "does this computer accept it".** If the certificate is public and valid, the usual result is that Rhino loads the plug-in; if an organisation's policy does not list your publisher, its administrator must add a signer rule for your certificate (`docs/APP_CONTROL.md`, option 1).

Also: the certificate expires (often after one to three years; the Artifact Signing ones after a few days, renewed by the service); because of the timestamp, files signed while it was valid stay valid, but new builds need the renewed certificate. Keep the keys and passwords out of the repository and out of the package.

## 11. What was tested, and what was not

**Tested** (on a Linux computer without internet, with throwaway keys; none of these is a trust claim):
- the signing commands of the jsign route with a PKCS#12 file (self-signed, and one issued by a throwaway authority), with the password passed as `env:` (and as `file:`), a local timestamp server, on `.dll`, `.rhp`, `.gha` and `.exe` files; third-party libraries left alone; a changed file and a changed signature caught; a wrong password stopped at the dry run (`scripts/test-signing.sh`);
- the argument shape of jsign's `TRUSTEDSIGNING` key store against a local stand-in for the Azure token and signing services written from jsign's own code and documentation (the requests carry the account, the profile and the bearer token; the stand-in is not Azure and the real service may differ in details);
- the argument shapes of the `DIGICERTONE`, `ESIGNER`, `AZUREKEYVAULT` and `SIGNPATH` key stores of sections 4.1 and 4.4: jsign accepts them (with the passwords or tokens through `env:`) and goes on to ask the service, which was not reachable from the test computer; nothing more is claimed for those services;
- the Azure token request (`scripts/signing/azure_token.py`) against that stand-in;
- the shell steps of the GitHub workflow, one by one, with those set-ups (`scripts/test-workflow.sh`), and the workflow's syntax with `actionlint` and `shellcheck`; the PowerShell steps and `scripts/package.ps1` only for syntax;
- the signature reader on 10 files really signed by Microsoft (the .NET Framework libraries shipped next to the plug-in): digest, signature calculation and certificate chain read without error.

**Not tested:** anything on Windows (`scripts/package.ps1`, Git Bash, `signtool`, the `sign` tool, `signtool verify`), the GitHub workflow on GitHub itself (nobody has run it there), any real certificate, any real Azure service or other cloud signing service, any real timestamp server, the placeholder-token route of section 5 with a real proxy, SmartScreen, Smart App Control and App Control themselves.

---

# Signer Terrain Builder : quoi faire, en étapes simples

*Français.* Ce que ce document dit est la version française de la partie anglaise ci-dessus.

**À quoi sert cette page.** Les fichiers programme de Terrain Builder ne sont pas signés, sauf si la personne qui fabrique le paquet possède un certificat de signature de code. Cette page dit à cette personne (le propriétaire) comment obtenir un paquet signé **sans être expert**, quelle voie convient à qui, sur quoi cliquer, ce que vous verrez à la fin et, en mots simples, ce qui a été testé et ce qui ne l'a pas été.

## 0. La réponse courte

Votre but est que la personne qui reçoit Terrain Builder sur un ordinateur Windows ne rencontre aucun avertissement et n'ait rien à changer. Trois choses décident. Seules les deux premières sont entre vos mains.

1. **Les fichiers programme doivent être signés avec un certificat que Windows approuve** (délivré par une autorité de certification publique, ou par Artifact Signing de Microsoft). Sans lui, Smart App Control et App Control for Business refusent les fichiers, et Windows affiche « éditeur inconnu ». Cette page explique comment l'obtenir.
2. **Le fichier doit arriver à la personne d'une façon que Windows ne marque pas « provenant d'Internet » avec une question à la clé.** Un zip téléchargé dans un navigateur est marqué ; Windows peut alors demander, ou SmartScreen peut afficher « Windows a protégé votre ordinateur ». Installer par le gestionnaire de paquets de Rhino, ou débloquer le zip avant de l'extraire, évite l'essentiel (`docs/START_HERE.fr.md`, partie 4.6).
3. **Windows doit connaître l'éditeur.** SmartScreen garde une réputation par éditeur et par fichier. Même un fichier correctement signé par un éditeur nouveau peut recevoir au début la question « Windows a protégé votre ordinateur ». Personne ne peut promettre combien de temps : c'est la décision de Microsoft et aucun réglage de ce projet n'y change rien.

Donc « ne déclenche jamais rien sur aucun ordinateur Windows » n'est **pas une promesse que ce projet peut faire**. Une signature approuvée publiquement est l'étape nécessaire et la seule entre vos mains ; le test de l'étape CO-96 et des étapes CO-20 à CO-23 de `docs/RHINO_VERIFICATION.fr.md` dit ce qui se passe vraiment sur un ordinateur donné.

## 1. Ce que fait la signature, et ce que personne ne peut promettre

- Une *signature* est un sceau sur chaque fichier programme (`TerrainBuilder.rhp`, `TerrainBuilder.Gh.gha`, les bibliothèques `Terra*.dll`, `terra.exe`) : elle dit qui l'a fait et qu'il n'a pas été modifié depuis.
- **Signer avec un certificat approuvé publiquement est ce qui permet à Smart App Control et à App Control for Business (les fonctions de Windows qui n'exécutent que des programmes approuvés) d'autoriser les fichiers.** Sans signature, un tel ordinateur les refuse (voir `docs/APP_CONTROL.md`).
- **Ce qu'on ne peut pas savoir d'ici :** si la stratégie *d'une organisation précise* approuve *un éditeur précis*. Une stratégie est la décision des gens qui gèrent cet ordinateur. Une signature d'une autorité de certification publique est la voie habituelle ; ce n'est pas une promesse. La seule réponse sûre est le test de l'étape CO-96 et des étapes CO-20 à CO-23 de `docs/RHINO_VERIFICATION.fr.md` sur l'ordinateur concerné.
- **Un certificat auto-signé n'est approuvé par aucune stratégie App Control ni Smart App Control ; il ne sert qu'à tester la chaîne de commandes.**

## 2. Quel certificat obtenir

| Choix | Ce que c'est | À savoir |
|---|---|---|
| **A. Microsoft Artifact Signing** (anciennement Trusted Signing) | Un service cloud Microsoft dans Azure : il garde la clé, vous envoyez les fichiers à signer. Les certificats ne durent que quelques jours et sont renouvelés par le service ; l'horodatage garde valables les anciennes signatures. | La clé ne quitte jamais Microsoft. Il faut un abonnement Azure et une vérification d'identité par Microsoft. **Qui peut utiliser le service (sociétés, particuliers, quels pays) a changé plus d'une fois et change encore : lisez la page actuelle de Microsoft avant de compter dessus, et n'achetez rien sur la foi de ce paragraphe.** Coût, tel que nous l'avons lu : environ dix dollars américains par mois pour le niveau de base (approximatif ; non vérifié par les auteurs ; les prix changent). |
| **B. Un certificat de signature de code d'une autorité publique** (DigiCert, Sectigo, SSL.com, GlobalSign ...) | Un certificat « OV » (organisation) ou « EV » (étendu) acheté pour une personne ou une société après une vérification d'identité qui prend des jours ou des semaines. | Depuis 2023 les autorités doivent garder la clé privée sur un jeton matériel ou dans leur service cloud : on ne reçoit donc en général **pas** un fichier à copier dans une fabrication. Demandez leur option de **signature cloud** (DigiCert KeyLocker / ONE, SSL.com eSigner et équivalents) et utilisez la voie `cloud` ci-dessous, ou un Azure Key Vault avec module matériel et la voie `azure-keyvault`. Coût, approximatif et non vérifié : quelques centaines de dollars américains par an pour un OV, plus pour un EV, la signature cloud parfois en supplément. |
| **C. L'autorité de certification de votre organisation** | Un certificat fourni par le service informatique. | Convient à une installation dans cette société : le service informatique ajoute votre signataire à sa stratégie App Control. Non approuvé ailleurs. |
| **D. Un certificat auto-signé** | Un certificat que vous fabriquez en une minute. | **Approuvé par personne.** Seulement pour tester que les commandes fonctionnent. |

SignPath (un service de signature gratuit pour les projets open source et payant sinon) est aussi géré par jsign (type de magasin `SIGNPATH`). La licence de Terrain Builder n'est pas encore choisie, donc ce n'est pas un projet open source, et nous ne l'avons pas essayé : si vous le voulez, utilisez la voie `cloud`.

Si vous êtes un particulier et non une société : le service de Microsoft, la validation individuelle d'une autorité publique, ou une société que vous créez sont les trois chemins. Lequel vous est ouvert dépend de votre pays ; cette page ne peut pas le dire.

## 3. Quelle voie convient à qui

| Vous êtes | Utilisez | Pourquoi |
|---|---|---|
| Toute personne avec un navigateur et un compte GitHub (le projet est déjà sur GitHub) | **Voie A, GitHub (section 4)** | Rien à installer. Le workflow installe ce dont il a besoin sur les ordinateurs de GitHub, fabrique, signe, vérifie le résultat sur un vrai Windows et vous laisse les fichiers. |
| Quelqu'un qui travaille avec un assistant (Claude) qui fabrique le paquet | **Voie B (section 5)** | Vous donnez à l'assistant un jeton de signature par un formulaire sécurisé ; rien n'est tapé dans un chat. Limitée aux services qui acceptent un jeton statique (voir les limites). |
| Quelqu'un d'à l'aise avec une ligne de commande sur son propre PC Windows | **Voie C (section 6)** | `scripts\package.ps1` vérifie les programmes nécessaires et lance la fabrication. Jamais exécuté sous Windows par ses auteurs. |

## 4. Voie A (recommandée) : le workflow GitHub, un navigateur suffit

`.github/workflows/release.yml` est une recette que GitHub suit sur ses propres ordinateurs quand vous appuyez sur un bouton. Vous n'avez rien à installer.

### 4.1 Une fois : créer les secrets et les variables

Sur la page du dépôt : **Settings** (barre du haut) > **Secrets and variables** (à gauche) > **Actions**. Il y a deux onglets.
- **Secrets** (pour les mots de passe et jetons : on peut les ajouter et les remplacer, personne ne peut les relire) : bouton **New repository secret**, tapez le *Name* exactement comme ci-dessous, collez le *Secret*, appuyez sur **Add secret**.
- **Variables** (pour les noms et adresses qui ne sont pas secrets) : onglet **Variables**, bouton **New repository variable**.

Choisissez ensuite la voie avec la variable **`SIGN_ROUTE`** (sans réglage, c'est `pfx`). Le reste dépend de la voie :

| `SIGN_ROUTE` | Ce que c'est | Secrets à créer | Variables à créer |
|---|---|---|---|
| `pfx` | Un **fichier** certificat (.pfx ou .p12) avec son mot de passe. Aussi pour un premier essai avec un certificat auto-signé. Tourne sous Linux (jsign). | `TERRA_SIGN_PFX_BASE64` (le fichier écrit en base64, voir 4.2), `TERRA_SIGN_STOREPASS` (son mot de passe). Facultatifs : `TERRA_SIGN_ALIAS`, `TERRA_SIGN_KEYPASS`, `TERRA_SIGN_CERTFILE_BASE64` (un fichier de chaîne de certificats, .p7b) | aucune |
| `artifact-signing` | Microsoft Artifact Signing, par jsign (`TRUSTEDSIGNING`). Tourne sous Linux. | `AZURE_TENANT_ID`, `AZURE_CLIENT_ID`, `AZURE_CLIENT_SECRET` (une « inscription d'application » qui a le rôle de signataire sur votre profil de certificat, voir 4.3) | `ARTIFACT_SIGNING_ENDPOINT` (par exemple `weu.codesigning.azure.net` : la région de votre compte), `ARTIFACT_SIGNING_ACCOUNT`, `ARTIFACT_SIGNING_PROFILE` |
| `azure-keyvault` | Un certificat dont la clé est dans un Azure Key Vault (par exemple délivré par une autorité dans un coffre à module matériel). Tourne sous Linux. | les trois mêmes secrets `AZURE_*` (l'application a besoin des rôles *Key Vault Crypto User* et *Key Vault Certificate User* sur le coffre) | `KEYVAULT_NAME`, `KEYVAULT_CERTIFICATE` |
| `cloud` | Tout autre service que jsign connaît (DigiCert ONE / KeyLocker, SSL.com eSigner, Google Cloud KMS, AWS KMS, SignPath ...). Tourne sous Linux. | `TERRA_SIGN_STOREPASS` (ce que jsign appelle le mot de passe du magasin : voir 4.4 pour le texte exact de chaque service), facultatifs `TERRA_SIGN_KEYPASS`, `TERRA_SIGN_ALIAS`, `TERRA_SIGN_CERTFILE_BASE64`, `TERRA_SIGN_CLIENT_P12_BASE64` (DigiCert ONE : le fichier du certificat client en base64) | `TERRA_SIGN_STORETYPE` (le nom jsign du service), facultatives `TERRA_SIGN_KEYSTORE`, `TERRA_SIGN_ALIAS` |
| `signtool` | Le `signtool` de Microsoft avec un fichier certificat, sur un ordinateur **Windows** de GitHub. Jamais exécuté. | `TERRA_SIGN_PFX_BASE64`, `TERRA_SIGN_PFX_PASSWORD` | aucune |
| `sign-tool` | L'outil `sign` de Microsoft avec Artifact Signing, sur un ordinateur **Windows** de GitHub. Jamais exécuté. | les trois secrets `AZURE_*` | `ARTIFACT_SIGNING_ENDPOINT` (avec `https://`), `ARTIFACT_SIGNING_ACCOUNT`, `ARTIFACT_SIGNING_PROFILE` |

Variables que vous pouvez ajouter quelle que soit la voie : `MANIFEST_URL` (l'adresse de la page de votre projet, `https://...` ; sans réglage, la page du dépôt sur github.com est utilisée), `TERRA_SIGN_TIMESTAMP_URL` (un autre serveur d'horodatage ; par défaut `http://timestamp.digicert.com`, et `http://timestamp.acs.microsoft.com` de Microsoft pour les deux voies Artifact Signing), et `ALLOW_UNTRUSTED_SIGNATURE` = `true` **seulement** pendant un essai avec un certificat auto-signé (sinon le contrôle Windows refuse une signature que Windows n'approuve pas, ce qui est le but).

### 4.2 Transformer le fichier certificat en secret (voies `pfx`, `signtool`)

Sous Windows, dans PowerShell (remplacez le chemin), copiez le fichier sous forme de texte dans le presse-papiers, puis collez-le dans la case du secret :

```
[Convert]::ToBase64String([IO.File]::ReadAllBytes("C:\keys\certificate.pfx")) | Set-Clipboard
```
Sur Mac ou Linux : `base64 -w0 certificate.pfx` (Linux) ou `base64 -i certificate.pfx | tr -d '\n'` (Mac). Le secret est gardé par GitHub ; la fabrication l'écrit dans un fichier temporaire supprimé à la fin.

### 4.3 Artifact Signing en quelques mots (voie `artifact-signing`)

Dans le portail Azure : créez un *compte Artifact Signing* (la région choisie donne le nom du point d'accès), terminez la *validation d'identité* (Microsoft vérifie qui vous êtes ; cela peut prendre des jours), créez un *profil de certificat* de confiance publique, puis une *inscription d'application* (Microsoft Entra ID > App registrations) avec un *secret client*, et dans le contrôle d'accès (IAM) du profil de certificat donnez à cette application le rôle **Artifact Signing Certificate Profile Signer** (les anciennes pages de Microsoft et la documentation de jsign disent *Trusted Signing Certificate Profile Signer* ou *Code Signing Certificate Profile Signer*). Les trois valeurs à copier sont l'*ID de l'annuaire (tenant)*, l'*ID de l'application (client)* et la *Valeur* du secret. Les noms de menus changent ; suivez le guide de démarrage actuel de Microsoft. Nous n'avons pas fait ces étapes nous-mêmes.

### 4.4 Ce que demande la voie `cloud`, service par service

La documentation de jsign (la version épinglée par ce projet est la 7.1) donne ces formes. Le texte de `TERRA_SIGN_STOREPASS` s'écrit exactement comme indiqué ; le workflow le donne à jsign par une variable d'environnement (`env:`), il n'est donc jamais sur une ligne de commande.

| Service | `TERRA_SIGN_STORETYPE` | `TERRA_SIGN_STOREPASS` | autre |
|---|---|---|---|
| DigiCert ONE / KeyLocker | `DIGICERTONE` | `<clé-api>\|signing-client.p12\|<mot de passe de ce fichier>` | secret `TERRA_SIGN_CLIENT_P12_BASE64` (le fichier du certificat client, en base64 : le workflow l'écrit sous le nom `signing-client.p12`) ; `TERRA_SIGN_ALIAS` = l'alias de la paire de clés |
| SSL.com eSigner | `ESIGNER` | `<nom d'utilisateur>\|<mot de passe>` | secret `TERRA_SIGN_KEYPASS` = le secret TOTP en base64 ; `TERRA_SIGN_ALIAS` = l'identifiant du credential |
| Autres (Google Cloud KMS, AWS KMS, HashiCorp Vault, SignPath ...) | le nom du manuel de jsign | comme dit le manuel | le manuel de jsign (https://ebourg.github.io/jsign/) donne le magasin, le mot de passe et l'alias de chacun |

Aucun de ces services n'a été essayé par nous : le texte ci-dessus est la documentation de jsign, et la voie générique n'est testée qu'avec un fichier PKCS#12 (section 11).

### 4.5 À chaque fois : appuyer sur le bouton

Sur la page du dépôt : **Actions** (barre du haut) > **Release package** (liste de gauche) > **Run workflow** (bouton gris à droite) > dans la case vous pouvez taper un nom pour la Release voulue, par exemple `v1.0.2` (laissez vide pour n'avoir que les fichiers) > le bouton vert **Run workflow**.

### 4.6 Ce que vous verrez

La page de l'exécution montre trois étapes, chacune avec une coche verte quand elle a réussi :
1. **Build, sign and package.** Les premières lignes vérifient que tout ce que vous deviez régler l'est ; sinon l'étape s'arrête en quelques secondes avec une croix rouge et une phrase qui nomme ce qui manque (par exemple *Set the secret TERRA_SIGN_STOREPASS*). Puis la signature est essayée sur un fichier jetable, puis le paquet est fabriqué et signé, puis contrôlé (aussi long qu'une fabrication sur n'importe quel ordinateur : des minutes).
2. **Open the package on Windows and read its signatures.** GitHub démarre un vrai ordinateur Windows, décompresse le paquet comme un utilisateur, compare les sommes de contrôle avec `Get-FileHash`, lance `terra.exe`, exécute `terra package check-folder`, et demande à Windows (`Get-AuthenticodeSignature`) ce qu'il pense de chaque fichier programme de Terrain Builder. **C'est la première vraie réponse à « Windows accepte-t-il votre signature »**, et elle arrive sans que vous possédiez un ordinateur Windows. Son résumé dit combien de fichiers Windows ne déclare pas *Valid* (avec un certificat auto-signé : tous, et l'étape s'arrête sauf si vous réglez `ALLOW_UNTRUSTED_SIGNATURE`).
3. **Draft Release** (seulement si vous avez tapé un nom, ou poussé une étiquette qui commence par `v`). Une Release *brouillon* contient le zip, le `.yak`, le `.rhi` et `SHA256SUMS`. Ouvrez la page d'accueil du dépôt, **Releases** à droite : lisez le brouillon, puis appuyez sur **Publish release** quand vous êtes satisfait. Une Release d'un dépôt privé n'est ouverte qu'aux personnes qui peuvent voir le dépôt ; pour donner les fichiers à d'autres, téléchargez-les et envoyez-les, ou rendez le dépôt public.

Sans nom, les fichiers sont au bas de la page de l'exécution, sous **Artifacts** : `terrain-builder-release`.

Si une étape échoue, cliquez dessus : la première ligne rouge dit pourquoi. Cas typiques : un secret manque (nommé) ; *Azure refused the sign-in* (mauvais tenant, client ou secret, ou l'application n'a pas le rôle de signataire) ; *signing check FAILED* (la commande de signature, avec le message de l'outil au-dessus) ; *Windows ... not Valid* (le certificat n'est pas de ceux que Windows approuve).

Les ordinateurs de GitHub sont facturés à la minute au-delà d'un quota gratuit qui dépend de votre offre et que GitHub modifie ; la page *Settings > Billing* l'indique. L'ordinateur Windows est facturé plus cher que Linux. Nous n'avons pas mesuré la durée d'une exécution sur GitHub.

## 5. Si un assistant fabrique le paquet pour vous

Vous pouvez préférer qu'un assistant (Claude, dans une session qui a ce projet) fabrique le paquet. L'assistant travaille sur une machine Linux, il utilise donc jsign. Le danger est la clé : **ne collez jamais un mot de passe, un jeton ou un certificat dans un chat.** L'assistant a un moyen sûr : il demande un *credential* avec un formulaire qui s'ouvre sur votre écran. Ce que vous tapez dans le formulaire est gardé pour **un seul nom d'hôte** (par exemple `weu.codesigning.azure.net`) et le proxy réseau de l'environnement de l'assistant l'ajoute aux requêtes vers cet hôte ; l'assistant ne voit jamais la valeur, et elle n'est dans aucun fichier du projet.

Ce que cela permet, et ce que cela ne permet pas :
- Cela convient à un service qui accepte un **jeton statique** dans un en-tête de requête. On donne alors à jsign un **texte provisoire** (`TERRA_SIGN_STOREPASS=placeholder-token`, un texte de votre choix, pas le vrai) ; jsign l'envoie comme son jeton, et le proxy le remplace par le credential gardé pour cet hôte. Le texte provisoire arrive au service à la place où arriverait un vrai jeton (vérifié contre un faux service local, section 11) ; que le proxy le remplace est une fonction de l'environnement de l'assistant que ce projet ne peut pas tester.
- Cela ne convient **pas** à ce qui demande plus qu'un en-tête : Artifact Signing de Microsoft veut un jeton d'accès Azure qui dure environ une heure (vous en donneriez un nouveau au début de chaque session : `az account get-access-token --resource https://codesigning.azure.net`, puis collez-le dans le formulaire), et un service qui demande un certificat client ou une connexion avec code à usage unique (DigiCert ONE avec son fichier client, SSL.com eSigner) ne se fait pas avec un seul en-tête. Pour ceux-là utilisez la voie A, où vous possédez les secrets.
- Un **fichier** certificat avec mot de passe ne peut pas être donné par le formulaire. Utilisez la voie A ou C.

Ce que fait l'assistant pour vous : régler `TERRA_SIGN_ROUTE=jsign`, `TERRA_SIGN_STORETYPE`, `TERRA_SIGN_KEYSTORE` (l'hôte ou le nom du magasin), `TERRA_SIGN_ALIAS`, `TERRA_SIGN_STOREPASS=<texte provisoire>`, lancer `scripts/package.sh --check-signing` (le test à blanc : quelques secondes) puis `scripts/package.sh --release --manifest-url https://<votre page de projet> --require-signed`, et rapporter le résultat et les fichiers. **Cette voie a été conçue d'après la documentation de l'environnement et n'a pas pu être exécutée ici, car elle demande votre vrai credential.** La première exécution est le test.

## 6. Voie C : fabriquer sur votre propre PC Windows

Ce dont la fabrication a vraiment besoin (l'ancienne version de cette page en oubliait l'essentiel) :

| Programme | Pourquoi | Où le trouver |
|---|---|---|
| **Git for Windows** | il apporte `bash` et les petits outils Unix du script (pas le `bash.exe` de `C:\Windows\System32`, qui lance WSL) | https://git-scm.com/download/win |
| **SDK .NET 8** (pas seulement le Runtime) | il compile tout, y compris les dispositions net7.0 et net48 du plug-in | https://dotnet.microsoft.com/download/dotnet/8.0 |
| **Python 3.8 ou plus récent** | quelques étapes du paquet (le zip, les sommes de contrôle, le contrôle des signatures) | https://www.python.org/downloads/ : cochez *Add python.exe to PATH*. Le `python3` qui ouvre le Microsoft Store n'est **pas** Python et les scripts l'ignorent. |
| accès Internet à NuGet | la fabrication télécharge les bibliothèques nécessaires, dont le runtime Windows de `terra.exe` | rien à installer |
| Java 11 ou plus récent, et jsign | **seulement** pour une voie jsign | https://adoptium.net/ et le jar de https://github.com/ebourg/jsign/releases |
| le SDK Windows (`signtool.exe`) | **seulement** pour `TERRA_SIGN_ROUTE=signtool` | https://developer.microsoft.com/windows/downloads/windows-sdk/ |

Pas nécessaires : `zip`, `unzip`, `sha256sum`, WSL.

Ensuite, dans PowerShell dans le dossier des sources : `.\scripts\package.ps1` (une fabrication de développement, non signée), `.\scripts\package.ps1 -CheckSigning`, ou `.\scripts\package.ps1 -Release -ManifestUrl https://<votre page de projet> -RequireSigned`. Le script cherche les programmes ci-dessus, nomme chacun de ceux qui manquent avec sa page, et lance `scripts/package.sh` avec le bash de Git for Windows. Si PowerShell refuse d'exécuter des scripts : `powershell -ExecutionPolicy Bypass -File .\scripts\package.ps1 ...`.

Signer depuis votre PC Windows, par voie (réglez les variables de la section 7 dans la même fenêtre PowerShell, avec `$env:NOM = "valeur"`) :
- `jsign` avec un fichier PKCS#12 ou un magasin cloud : même fonctionnement que sur GitHub (demande Java). Avec un **jeton matériel ou une carte à puce** branché sur ce PC (types de magasin jsign `YUBIKEY`, `ETOKEN`, `PKCS11`, `PIV` ...) : jsign les gère, sur votre propre ordinateur seulement (un ordinateur de GitHub n'a pas de jeton) ; le code PIN du jeton est le mot de passe du magasin ; non testé ici, aucun jeton n'était disponible.
- `signtool` avec un certificat **dans le magasin Windows ou sur un jeton matériel** (`TERRA_SIGN_THUMBPRINT`) ou dans un fichier (`TERRA_SIGN_PFX` et `TERRA_SIGN_PFX_PASSWORD` ; signtool prend le mot de passe sur sa ligne de commande, qu'un autre utilisateur du même ordinateur pourrait lire un instant : préférez le magasin). Le script trouve `signtool.exe` dans le dossier du SDK Windows tout seul.
- **WSL n'est pas une voie.** `signtool.exe` est un programme Windows et ne peut pas ouvrir les fichiers du disque Linux de WSL. Dans WSL utilisez `jsign` (c'est du Java et cela y fonctionne), ou Git Bash, ou la voie A.

**Limite honnête :** `scripts/package.sh` et `scripts/package.ps1` n'ont été exécutés que sous Linux. Sous Windows (Git Bash) leurs auteurs ne les ont jamais vus tourner ; les endroits où Git Bash diffère (formes de chemins comme `/c/...`, arguments qui commencent par `/`, le `python3` du Microsoft Store) ont été traités par lecture, pas par essai.

## 7. Les voies de `scripts/sign_binaries.sh` (ce qu'utilisent le workflow et l'assistant)

`scripts/package.sh` appelle `scripts/sign_binaries.sh`, qui lit **une** voie dans des variables d'environnement. Vous pouvez à la place définir votre propre `TERRA_SIGN_CMD` (et `TERRA_VERIFY_CMD`), qui remplace alors ce que produirait une voie (`{file}` désigne le fichier).

Chaque voie signe en SHA-256 et ajoute un **horodatage RFC 3161** (serveur par défaut `http://timestamp.digicert.com` ; changez-le avec `TERRA_SIGN_TIMESTAMP_URL`). L'horodatage garde la signature valable après l'expiration du certificat. `TERRA_SIGN_TIMESTAMP_URL=none` le supprime, pour des tests sans internet seulement (jsign horodate toujours pour `TRUSTEDSIGNING`).

**Les mots de passe ne sont jamais mis sur une ligne de commande** par la voie jsign : jsign lit lui-même `--storepass env:TERRA_SIGN_STOREPASS` et `--keypass env:TERRA_SIGN_KEYPASS` dans l'environnement (une fonction de jsign depuis la version 4.1), si bien qu'un autre utilisateur du même ordinateur ne peut pas les lire dans la liste des processus. La voie `signtool` fait exception (`/p` n'a pas de telle forme) : utilisez un certificat du magasin (`TERRA_SIGN_THUMBPRINT`) quand c'est possible. Les voies Azure prennent leur secret dans l'environnement et l'envoient à Azure en HTTPS (`scripts/signing/azure_token.py`).

- **Voie `jsign`** (tout système avec Java : Linux, macOS, Windows, un exécuteur GitHub). [jsign](https://github.com/ebourg/jsign) signe des fichiers programme Windows sans Windows, avec un fichier PKCS#12, une clé matérielle ou un magasin de clés cloud. La version épinglée et testée par ce projet est la **7.1** (https://github.com/ebourg/jsign/releases/download/7.1/jsign-7.1.jar, SHA-256 `cfb48b07fdd2ee199bfc9e71d8dccdde67a799c4793602e446c7a101be62b3c4`). Réglez `TERRA_SIGN_ROUTE=jsign`, `TERRA_SIGN_JSIGN` (`java -jar /chemin/jsign-7.1.jar`), `TERRA_SIGN_KEYSTORE` (le fichier, le nom du magasin ou le point d'accès), `TERRA_SIGN_STOREPASS` (mot de passe ou jeton), et au besoin `TERRA_SIGN_STORETYPE` (`PKCS12` par défaut ; `AZUREKEYVAULT`, `TRUSTEDSIGNING`, `DIGICERTONE`, `ESIGNER`, `AWS`, `GOOGLECLOUD`, `SIGNPATH`, `YUBIKEY` ...), `TERRA_SIGN_ALIAS`, `TERRA_SIGN_KEYPASS`, `TERRA_SIGN_CERTFILE`. Pour `TRUSTEDSIGNING` et `AZUREKEYVAULT`, au lieu d'un jeton prêt : `AZURE_TENANT_ID`, `AZURE_CLIENT_ID`, `AZURE_CLIENT_SECRET` (le jeton est obtenu pour vous). Pour `TRUSTEDSIGNING` le magasin est le point d'accès, l'alias est `<compte>/<profil de certificat>` et le mot de passe est un jeton d'accès Azure (documentation de jsign) ; `scripts/sign_binaries.sh --print` montre la ligne pour vos variables.
- **Voie `signtool`** (Windows, un fichier certificat ou un certificat du magasin Windows). Réglez `TERRA_SIGN_ROUTE=signtool` et `TERRA_SIGN_PFX` avec `TERRA_SIGN_PFX_PASSWORD` (un fichier certificat) ou `TERRA_SIGN_THUMBPRINT` (l'empreinte SHA-1 d'un certificat du magasin ou d'un jeton). Le script cherche `signtool.exe` (`TERRA_SIGNTOOL`, le PATH, puis le dossier du SDK Windows), convertit les chemins de fichiers pour Windows sous Git Bash et l'empêche de réécrire les arguments de la forme `/fd`. Il refuse de s'exécuter dans WSL, en disant pourquoi. Jamais exécuté sous Windows.
- **Voie `artifact-signing`** (Microsoft Artifact Signing, par l'outil .NET `sign`). Il faut un **ordinateur Windows x64 ou ARM64 avec le SDK .NET 10 ou plus récent** (c'est ce que le paquet de l'outil dit exiger). Installez l'outil une fois : `dotnet tool install --global --prerelease sign`. Réglez `TERRA_SIGN_ROUTE=artifact-signing`, `TERRA_SIGN_ARTIFACT_ENDPOINT` (`https://<région>.codesigning.azure.net`), `TERRA_SIGN_ARTIFACT_ACCOUNT`, `TERRA_SIGN_ARTIFACT_PROFILE` et la connexion Azure habituelle (`AZURE_TENANT_ID`, `AZURE_CLIENT_ID`, `AZURE_CLIENT_SECRET`, ou `az login`). Les noms d'options ont été lus dans le paquet publié de l'outil (une préversion, 0.9.1-beta.26608.1 du 8 décembre 2026) ; l'outil n'a **pas été exécuté** (Windows seulement). Microsoft a déjà renommé le service et ses options une fois : si le test à blanc dit qu'une option est inconnue, lancez `sign code artifact-signing --help` et définissez `TERRA_SIGN_CMD` vous-même. Sous Linux ou dans l'environnement de l'assistant, utilisez plutôt la voie jsign `TRUSTEDSIGNING`.

## 8. Essayer avant la longue fabrication (le test à blanc)

`scripts/sign_binaries.sh --print` montre les deux lignes de commande (les secrets restent dans leurs variables d'environnement) ; `scripts/package.sh --check-signing` signe un fichier **jetable** avec votre voie et le relit : quelques secondes, sans fabrication. `scripts/package.sh` lance ce même contrôle tout au début, **avant** la fabrication qui dure des minutes : un mauvais mot de passe, un outil absent, un certificat qui n'est pas un certificat de signature de code ou un serveur d'horodatage injoignable l'arrête là, en mots simples (`signing check FAILED: ...`). Quand il réussit, il le dit et rappelle que cela prouve la chaîne de commandes, pas la confiance.

## 9. Fabriquer la version à la main

`scripts/package.sh --release --manifest-url https://<adresse de votre page de projet> --require-signed`. `--release` refuse de s'exécuter sans vraie adresse : https, un vrai nom d'hôte avec un point, pas un nombre, pas un nom réservé aux exemples ou à l'ordinateur lui-même (l'adresse d'une fabrication de développement, `https://example.invalid/terrain-builder`, est un emplacement provisoire à ne jamais livrer). `--require-signed` fait échouer le contrôle du paquet si un fichier programme n'est pas signé. Un paquet signé diffère octet par octet d'une fabrication à l'autre (chaque signature porte une heure) ; la fabrication de développement non signée est reproductible.

## 10. Comment savoir que cela a marché, et ce qui est vérifié exactement

1. La fin de la fabrication dit `signing: the signing command ran on N file(s); reading each one back showed a signature block that belongs to its content`. Ce que la « relecture » vérifie (`scripts/signing/verify_authenticode.py`) : le fichier a un bloc de signature, l'empreinte qu'il contient égale celle des octets du fichier (le fichier n'a donc pas été modifié après la signature), le calcul de la signature se vérifie avec la clé publique du certificat du signataire (clés RSA), les certificats du bloc sont signés chacun par le suivant, le certificat n'a pas expiré (ou la signature porte un horodatage). **Ce qu'elle ne vérifie pas :** que Windows approuve le certificat (la chaîne jusqu'à une racine approuvée), que le certificat n'est pas révoqué, l'heure de l'horodatage, ni que le certificat a le droit de signer du code. **Seul Windows peut le dire** : `signtool verify /pa <fichier>`, ou `Get-AuthenticodeSignature`, que l'étape Windows du workflow GitHub exécute pour vous.
2. `terra package check dist/terrain-builder-<version>-rh8_0-any.yak` affiche `P13 ... all N program files carry an Authenticode signature (its validity and your policy's trust are not checked here)` (avant la signature : `N of N program files are not signed`). `signing.json` dans le paquet liste chaque fichier `signed`. Cela lit les fichiers eux-mêmes ; rien n'est « signé » parce qu'un script l'a dit.
3. Sous Windows : clic droit sur `TerrainBuilder.rhp` > *Propriétés* > *Signatures numériques* : votre nom et l'horodatage ; ou `signtool verify /pa TerrainBuilder.rhp` ; ou en PowerShell `Get-AuthenticodeSignature .\TerrainBuilder.rhp` (l'état `Valid` est Windows qui dit approuver la chaîne).
4. Dans Rhino, `TerrainAbout` affiche une ligne *Signature du code :* qui dit combien de fichiers portent une signature.
5. Sur un ordinateur qui applique App Control ou dont Smart App Control est actif, refaites les étapes CO-20 à CO-23 de `docs/RHINO_VERIFICATION.fr.md`, et l'étape CO-96 pour ce que Windows dit d'un zip téléchargé. **C'est la seule réponse à « cet ordinateur l'accepte-t-il ».** Si le certificat est public et valide, le résultat habituel est que Rhino charge le plug-in ; si la stratégie d'une organisation ne liste pas votre éditeur, son administrateur doit ajouter une règle de signataire pour votre certificat (`docs/APP_CONTROL.md`, option 1).

Aussi : le certificat expire (souvent après un à trois ans ; ceux d'Artifact Signing après quelques jours, renouvelés par le service) ; grâce à l'horodatage, les fichiers signés pendant sa validité restent valables, mais les nouvelles fabrications demandent le certificat renouvelé. Gardez les clés et les mots de passe hors du dépôt et hors du paquet.

## 11. Ce qui a été testé, et ce qui ne l'a pas été

**Testé** (sur un ordinateur Linux sans internet, avec des clés jetables ; rien de cela n'est une affirmation de confiance) :
- les commandes de signature de la voie jsign avec un fichier PKCS#12 (auto-signé, et délivré par une autorité jetable), avec le mot de passe passé en `env:` (et en `file:`), un serveur d'horodatage local, sur des fichiers `.dll`, `.rhp`, `.gha` et `.exe` ; bibliothèques tierces laissées intactes ; un fichier modifié et une signature modifiée détectés ; un mauvais mot de passe arrêté au test à blanc (`scripts/test-signing.sh`) ;
- la forme des arguments du magasin `TRUSTEDSIGNING` de jsign contre un faux service local des services Azure de jeton et de signature, écrit d'après le code et la documentation de jsign (les requêtes portent le compte, le profil et le jeton ; le faux service n'est pas Azure et le vrai service peut différer dans des détails) ;
- les formes d'arguments des magasins `DIGICERTONE`, `ESIGNER`, `AZUREKEYVAULT` et `SIGNPATH` des sections 4.1 et 4.4 : jsign les accepte (mots de passe ou jetons par `env:`) et passe à l'appel du service, qui n'était pas joignable depuis l'ordinateur de test ; rien de plus n'est affirmé pour ces services ;
- la requête de jeton Azure (`scripts/signing/azure_token.py`) contre ce faux service ;
- les étapes shell du workflow GitHub, une par une, avec ces montages (`scripts/test-workflow.sh`), et la syntaxe du workflow avec `actionlint` et `shellcheck` ; les étapes PowerShell et `scripts/package.ps1` seulement pour la syntaxe ;
- le lecteur de signatures sur 10 fichiers réellement signés par Microsoft (les bibliothèques .NET Framework livrées à côté du plug-in) : empreinte, calcul de la signature et chaîne de certificats lus sans erreur.

**Non testé :** tout ce qui se passe sous Windows (`scripts/package.ps1`, Git Bash, `signtool`, l'outil `sign`, `signtool verify`), le workflow GitHub sur GitHub lui-même (personne ne l'y a exécuté), tout vrai certificat, tout vrai service Azure ou autre service de signature cloud, tout vrai serveur d'horodatage, la voie du texte provisoire de la section 5 avec un vrai proxy, SmartScreen, Smart App Control et App Control eux-mêmes.
