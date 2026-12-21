# Signing Terrain Builder: what to do, in plain steps

English first, French below (*Français*, further down).

**What this page is for.** Terrain Builder's program files are not signed unless the person who builds the package has a code-signing certificate. This page tells that person (the owner) the **one thing** to set up so that every package they build is signed, and how to check that it worked.
It is written for someone who is not an expert. Nothing here needs you to change the program.

## 1. What signing does, and what nobody can promise

- A *signature* is a seal on each program file (`TerrainBuilder.rhp`, `TerrainBuilder.Gh.gha`, the `Terra*.dll` libraries, `terra.exe`) that says who made it and that it has not been changed since.
- **Signing with a publicly trusted certificate is what lets Smart App Control and App Control for Business (the Windows features that only run trusted programs) allow the files.** Without a signature, such a computer refuses them (see `docs/APP_CONTROL.md`).
- **What cannot be known from here:** whether *a particular organisation's* policy trusts *a particular publisher*. A policy is the decision of the people who run that computer. A signature from a public certificate authority is the usual way to be accepted; it is not a promise. The one sure answer is the test in step 6 on the computer in question (steps CO-20 to CO-23 of `docs/RHINO_VERIFICATION.md`).
- **What was tested while this was written:** the jsign route (below) with a *throwaway self-signed certificate* and a *throwaway timestamp server on the same machine*: the signature was applied to `.dll`, `.rhp`, `.gha` and `.exe` files, third-party libraries were left alone, a changed file was caught, and `terra package check` then reported the files as signed. **A self-signed certificate is not trusted by any App Control or Smart App Control policy; it exists only to test the plumbing.**
  **Not tested:** the `signtool` route and the `sign` tool route (they need Windows), any real certificate, any real timestamp server (the machine this was written on has no internet), `signtool verify` on Windows, and the GitHub workflow.

## 2. Which certificate to get

| Choice | What it is | Good to know |
|---|---|---|
| **A. Microsoft Artifact Signing** (formerly Trusted Signing) | A Microsoft cloud service in Azure: it keeps the key, you send files to be signed. | The key never leaves Microsoft. Needs an Azure subscription and an identity check that depends on your country and whether you are a company or an individual: read Microsoft's page before you plan on it. |
| **B. A code-signing certificate from a public certificate authority** (DigiCert, Sectigo, SSL.com, GlobalSign ...) | An "OV" or "EV" certificate bought for a person or company, after an identity check. | Since 2023 the authorities must keep the private key on a hardware token or in their cloud service, so you usually do **not** receive a file you can copy into a build. Use the authority's cloud signing service with route 3, or their token on one computer with route 1. |
| **C. Your organisation's own certificate authority** | A certificate from the company's IT. | Right for an installation inside that company: IT adds your signer to its App Control policy. Not trusted anywhere else. |
| **D. A self-signed certificate** | One you make yourself in a minute. | **Trusted by nobody.** Only for testing that the commands work. |

## 3. The one thing you set: the route

Set the environment for **one** of three routes. `scripts/sign_binaries.sh` builds the signing command and the check command from it; `scripts/package.sh` calls the script. You may instead set your own `TERRA_SIGN_CMD` (and `TERRA_VERIFY_CMD`), which then replaces what a route would produce (`{file}` stands for the file).

Every route signs with SHA-256 and adds an **RFC 3161 timestamp** (default server `http://timestamp.digicert.com`; change it with `TERRA_SIGN_TIMESTAMP_URL`). The timestamp keeps the signature valid after the certificate expires. `TERRA_SIGN_TIMESTAMP_URL=none` turns it off, for tests without internet only.

### Route 1: `TERRA_SIGN_ROUTE=signtool` (Windows, a certificate file or a certificate in the Windows store)

You need Windows with the Windows SDK (it has `signtool.exe`), and a way to run `scripts/package.sh` there (WSL, or Git Bash with `zip` and `sha256sum`).

```
TERRA_SIGN_ROUTE=signtool
TERRA_SIGN_PFX=C:\keys\terrain.pfx          and      TERRA_SIGN_PFX_PASSWORD=...       (a certificate file)
   or  TERRA_SIGN_THUMBPRINT=<the SHA-1 thumbprint of a certificate in the Windows store>   (a token or the store)
```
The command the script runs is:
`TERRA_SIGN_CMD`   = `signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 /f "$TERRA_SIGN_PFX" /p "$TERRA_SIGN_PFX_PASSWORD" {file}`
`TERRA_VERIFY_CMD` = `signtool verify /pa {file}`

### Route 2: `TERRA_SIGN_ROUTE=artifact-signing` (Microsoft Artifact Signing, through the `sign` .NET tool)

You need a **Windows x64 or ARM64 computer with the .NET 10 SDK or later** (that is what the tool's own package says it needs; it does not install on Linux). Install the tool once: `dotnet tool install --global --prerelease sign`. In the Azure portal create an Artifact Signing account and a certificate profile (Microsoft's page shows how), and give a service account the signer role of that certificate profile (*Artifact Signing Certificate Profile Signer*; older Microsoft pages call it *Trusted Signing Certificate Profile Signer*). Then:
```
TERRA_SIGN_ROUTE=artifact-signing
TERRA_SIGN_ARTIFACT_ENDPOINT=https://<region>.codesigning.azure.net
TERRA_SIGN_ARTIFACT_ACCOUNT=<account name>        TERRA_SIGN_ARTIFACT_PROFILE=<certificate profile name>
AZURE_TENANT_ID, AZURE_CLIENT_ID, AZURE_CLIENT_SECRET   (the service account; or run `az login` first)
```
`TERRA_SIGN_CMD`   = `sign code artifact-signing --artifact-signing-endpoint "$TERRA_SIGN_ARTIFACT_ENDPOINT" --artifact-signing-account "$TERRA_SIGN_ARTIFACT_ACCOUNT" --artifact-signing-certificate-profile "$TERRA_SIGN_ARTIFACT_PROFILE" --file-digest SHA256 --timestamp-url http://timestamp.digicert.com --timestamp-digest SHA256 {file}`
`TERRA_VERIFY_CMD` = the script's own block check (`verify_authenticode.py`: the signature block belongs to this content and carries a timestamp); on Windows you can add `signtool verify /pa` as `TERRA_VERIFY_CMD`.
The option names above were read from the published package of the tool (version 0.9.1-beta.26608.1 of 8 December 2026: `--artifact-signing-endpoint`, `--artifact-signing-account`, `--artifact-signing-certificate-profile`, `--file-digest`, `--timestamp-url`, `--timestamp-digest`); the tool was **not run** (it is Windows only). Microsoft renamed the service and its options once already, and the tool is a prerelease: if the dry run says an option is unknown, or if you need a particular Azure sign-in (`--azure-credential-type`), run `sign code artifact-signing --help` and set `TERRA_SIGN_CMD` yourself.

### Route 3: `TERRA_SIGN_ROUTE=jsign` (any system with Java: Linux, macOS, Windows, a GitHub runner)

[jsign](https://github.com/ebourg/jsign) (7.x) signs Windows program files without Windows, with a PKCS#12 file, a hardware key, or a cloud key store (Azure Key Vault, AWS KMS, Google Cloud KMS, DigiCert ONE, SSL.com eSigner, Artifact Signing ...).
Download the jar from the project's release page and keep it where the build can read it.
```
TERRA_SIGN_ROUTE=jsign
TERRA_SIGN_JSIGN="java -jar /path/jsign-7.1.jar"
TERRA_SIGN_KEYSTORE=/path/cert.p12      (or the cloud key store name)      TERRA_SIGN_STOREPASS=<its password or token>
TERRA_SIGN_STORETYPE=PKCS12 (default; others: AZUREKEYVAULT, AWS, GOOGLECLOUD, DIGICERTONE, ESIGNER, TRUSTEDSIGNING, YUBIKEY ...)
optional: TERRA_SIGN_ALIAS, TERRA_SIGN_KEYPASS, TERRA_SIGN_CERTFILE (the certificate chain for a cloud key)
```
`TERRA_SIGN_CMD`   = `java -jar jsign-7.1.jar --keystore "$TERRA_SIGN_KEYSTORE" --storetype PKCS12 --storepass "$TERRA_SIGN_STOREPASS" --alg SHA-256 --tsaurl http://timestamp.digicert.com --tsmode RFC3161 {file}`
`TERRA_VERIFY_CMD` = the script's own block check (as in route 2).

## 4. Try it before the long build (the dry run)

```
scripts/sign_binaries.sh --print     # shows the two command lines (the secrets stay in their environment variables)
scripts/sign_binaries.sh --check     # signs a THROWAWAY file with your route and checks it: seconds, no build
```
`scripts/package.sh` runs the same `--check` first thing, **before** the build that takes minutes. A wrong password, a missing tool, a certificate that is not a code-signing certificate or a timestamp server that cannot be reached stops it there, in plain words (`signing check FAILED: ...`). When it passes it says so and reminds you that this proves the plumbing, not trust.

## 5. Build the release

```
scripts/package.sh --release --manifest-url https://<the address of your project page> --require-signed
```
`--release` refuses to run without a real address (the address in a developer build, `https://example.invalid/terrain-builder`, is a placeholder and must never be shipped). `--require-signed` makes the package check fail if any Terrain Builder program file is unsigned. A package built with signing differs byte for byte from run to run (each signature carries a time); an unsigned developer build is reproducible.

**On GitHub (no computer of your own).** `.github/workflows/release.yml` builds on a GitHub runner with the jsign route. In the repository: *Settings > Secrets and variables > Actions*.
**Secrets** (never typed into a file): `TERRA_SIGN_PFX_BASE64` (your PKCS#12 file as base64: `base64 -w0 cert.p12`) **or** `TERRA_SIGN_KEYSTORE_NAME` (a cloud key store name), `TERRA_SIGN_STOREPASS` (its password or token), optional `TERRA_SIGN_ALIAS`, `TERRA_SIGN_KEYPASS`, `TERRA_SIGN_CERTFILE_BASE64`.
**Variables:** `MANIFEST_URL` (the project page address) and optionally `TERRA_SIGN_STORETYPE`, `TERRA_SIGN_TIMESTAMP_URL`.
Then *Actions > Release package > Run workflow*. The job stops before the build, with a message, if something above is missing. It could not be run by the builder of this page: treat the first run as a test.

## 6. How you know it worked, and what you will see

1. The end of the build says `signing: the signing command ran on N file(s) and each passed its verify step`.
2. `terra package check dist/terrain-builder-<version>-rh8_0-any.yak` prints `P13 ... all N program files carry an Authenticode signature` (before signing it said `N of N program files are not signed`). `signing.json` inside the package lists each file as `signed`. This reads the files themselves; nothing is "signed" because a script said so.
3. On Windows, right-click `TerrainBuilder.rhp` > *Properties* > *Digital Signatures*: your name and the timestamp; or `signtool verify /pa TerrainBuilder.rhp`; or in PowerShell `Get-AuthenticodeSignature .\TerrainBuilder.rhp`.
4. In Rhino, `TerrainAbout` prints a *Code signing:* line saying how many files carry a signature.
5. On a computer that enforces App Control or has Smart App Control on, repeat steps CO-20 to CO-23 of `docs/RHINO_VERIFICATION.md`. **That is the only answer to "does this computer accept it".** If the certificate is public and valid, the usual result is that Rhino loads the plug-in; if an organisation's policy does not list your publisher, its administrator must add a signer rule for your certificate (`docs/APP_CONTROL.md`, option 1).

Also: the certificate expires (often after one to three years); because of the timestamp, files signed while it was valid stay valid, but new builds need the renewed certificate. Keep the keys and passwords out of the repository and out of the package.

---

# Signer Terrain Builder : quoi faire, en étapes simples

*Français.* Ce que ce document dit est la version française de la partie anglaise ci-dessus.

**À quoi sert cette page.** Les fichiers programme de Terrain Builder ne sont pas signés, sauf si la personne qui fabrique le paquet possède un certificat de signature de code. Cette page dit à cette personne (le propriétaire) **la seule chose** à mettre en place pour que chaque paquet soit signé, et comment vérifier que cela a marché. Elle est écrite pour quelqu'un qui n'est pas expert. Rien ici ne demande de modifier le programme.

## 1. Ce que fait la signature, et ce que personne ne peut promettre

- Une *signature* est un sceau sur chaque fichier programme (`TerrainBuilder.rhp`, `TerrainBuilder.Gh.gha`, les bibliothèques `Terra*.dll`, `terra.exe`) : elle dit qui l'a fait et qu'il n'a pas été modifié depuis.
- **Signer avec un certificat approuvé publiquement est ce qui permet à Smart App Control et à App Control for Business (les fonctions de Windows qui n'exécutent que des programmes approuvés) d'autoriser les fichiers.** Sans signature, un tel ordinateur les refuse (voir `docs/APP_CONTROL.md`).
- **Ce qu'on ne peut pas savoir d'ici :** si la stratégie *d'une organisation précise* approuve *un éditeur précis*. Une stratégie est la décision des gens qui gèrent cet ordinateur. Une signature d'une autorité de certification publique est la voie habituelle ; ce n'est pas une promesse. La seule réponse sûre est le test de l'étape 6 sur l'ordinateur concerné (étapes CO-20 à CO-23 de `docs/RHINO_VERIFICATION.md`).
- **Ce qui a été testé pendant la rédaction :** la voie jsign (ci-dessous) avec un *certificat auto-signé jetable* et un *serveur d'horodatage jetable sur la même machine* : la signature a été appliquée à des fichiers `.dll`, `.rhp`, `.gha` et `.exe`, les bibliothèques tierces ont été laissées intactes, un fichier modifié a été détecté, et `terra package check` a ensuite déclaré les fichiers signés. **Un certificat auto-signé n'est approuvé par aucune stratégie App Control ni Smart App Control ; il ne sert qu'à tester la chaîne de commandes.**
  **Non testé :** la voie `signtool` et la voie de l'outil `sign` (elles demandent Windows), un vrai certificat, un vrai serveur d'horodatage (la machine de rédaction n'a pas d'internet), `signtool verify` sous Windows, et le workflow GitHub.

## 2. Quel certificat obtenir

| Choix | Ce que c'est | À savoir |
|---|---|---|
| **A. Microsoft Artifact Signing** (anciennement Trusted Signing) | Un service cloud Microsoft dans Azure : il garde la clé, vous envoyez les fichiers à signer. | La clé ne quitte jamais Microsoft. Il faut un abonnement Azure et une vérification d'identité qui dépend de votre pays et de votre statut (société ou particulier) : lisez la page de Microsoft avant de compter dessus. |
| **B. Un certificat de signature de code d'une autorité publique** (DigiCert, Sectigo, SSL.com, GlobalSign ...) | Un certificat « OV » ou « EV » acheté pour une personne ou une société après vérification d'identité. | Depuis 2023 les autorités doivent garder la clé privée sur un jeton matériel ou dans leur service cloud : on ne reçoit donc en général **pas** un fichier à copier dans une fabrication. Utilisez leur service de signature cloud avec la voie 3, ou leur jeton sur un ordinateur avec la voie 1. |
| **C. L'autorité de certification de votre organisation** | Un certificat fourni par le service informatique. | Convient à une installation dans cette société : le service informatique ajoute votre signataire à sa stratégie App Control. Non approuvé ailleurs. |
| **D. Un certificat auto-signé** | Un certificat que vous fabriquez en une minute. | **Approuvé par personne.** Seulement pour tester que les commandes fonctionnent. |

## 3. La seule chose à régler : la voie

Réglez l'environnement d'**une** des trois voies. `scripts/sign_binaries.sh` construit à partir de là la commande de signature et la commande de vérification ; `scripts/package.sh` appelle ce script. Vous pouvez à la place définir votre propre `TERRA_SIGN_CMD` (et `TERRA_VERIFY_CMD`), qui remplace alors ce que produirait une voie (`{file}` désigne le fichier).

Chaque voie signe en SHA-256 et ajoute un **horodatage RFC 3161** (serveur par défaut `http://timestamp.digicert.com` ; changez-le avec `TERRA_SIGN_TIMESTAMP_URL`). L'horodatage garde la signature valable après l'expiration du certificat. `TERRA_SIGN_TIMESTAMP_URL=none` le supprime, pour des tests sans internet seulement.

- **Voie 1 : `TERRA_SIGN_ROUTE=signtool`** (Windows, un fichier certificat ou un certificat du magasin Windows). Il faut Windows avec le SDK Windows (`signtool.exe`) et un moyen d'exécuter `scripts/package.sh` (WSL, ou Git Bash avec `zip` et `sha256sum`). Réglez `TERRA_SIGN_PFX` et `TERRA_SIGN_PFX_PASSWORD` (un fichier certificat) ou `TERRA_SIGN_THUMBPRINT` (l'empreinte SHA-1 d'un certificat du magasin ou d'un jeton). Les lignes `TERRA_SIGN_CMD` et `TERRA_VERIFY_CMD` sont celles données en anglais ci-dessus.
- **Voie 2 : `TERRA_SIGN_ROUTE=artifact-signing`** (Microsoft Artifact Signing, par l'outil .NET `sign`). Il faut un **ordinateur Windows x64 ou ARM64 avec le SDK .NET 10 ou plus récent** (c'est ce que le paquet de l'outil dit exiger ; il ne s'installe pas sous Linux). Installez l'outil une fois : `dotnet tool install --global --prerelease sign`. Dans le portail Azure, créez un compte Artifact Signing et un profil de certificat, et donnez à un compte de service le rôle *Artifact Signing Certificate Profile Signer*. Réglez `TERRA_SIGN_ARTIFACT_ENDPOINT`, `TERRA_SIGN_ARTIFACT_ACCOUNT`, `TERRA_SIGN_ARTIFACT_PROFILE` et la connexion Azure habituelle (`AZURE_TENANT_ID`, `AZURE_CLIENT_ID`, `AZURE_CLIENT_SECRET`, ou `az login`). Les noms d'options ont été lus dans le paquet publié de l'outil (version 0.9.1-beta.26608.1 du 8 décembre 2026) ; l'outil n'a **pas été exécuté** (Windows seulement). Si le test à blanc dit qu'une option est inconnue, ou si vous voulez une connexion Azure particulière (`--azure-credential-type`), lancez `sign code artifact-signing --help` et définissez `TERRA_SIGN_CMD` vous-même.
- **Voie 3 : `TERRA_SIGN_ROUTE=jsign`** (tout système avec Java : Linux, macOS, Windows, un exécuteur GitHub). [jsign](https://github.com/ebourg/jsign) (7.x) signe des fichiers programme Windows sans Windows, avec un fichier PKCS#12, une clé matérielle ou un magasin de clés cloud. Téléchargez le jar depuis la page des versions du projet. Réglez `TERRA_SIGN_JSIGN` (`java -jar /chemin/jsign-7.1.jar`), `TERRA_SIGN_KEYSTORE` (le fichier ou le nom du magasin), `TERRA_SIGN_STOREPASS` (mot de passe ou jeton), et au besoin `TERRA_SIGN_STORETYPE`, `TERRA_SIGN_ALIAS`, `TERRA_SIGN_KEYPASS`, `TERRA_SIGN_CERTFILE`.

## 4. Essayer avant la longue fabrication (le test à blanc)

`scripts/sign_binaries.sh --print` montre les deux lignes de commande (les secrets restent dans leurs variables d'environnement) ; `scripts/sign_binaries.sh --check` signe un fichier **jetable** avec votre voie et le vérifie : quelques secondes, sans fabrication. `scripts/package.sh` lance ce même `--check` tout au début, **avant** la fabrication qui dure des minutes : un mauvais mot de passe, un outil absent, un certificat qui n'est pas un certificat de signature de code ou un serveur d'horodatage injoignable l'arrête là, en mots simples (`signing check FAILED: ...`).

## 5. Fabriquer la version

`scripts/package.sh --release --manifest-url https://<adresse de votre page de projet> --require-signed`. `--release` refuse de s'exécuter sans vraie adresse (l'adresse d'une fabrication de développement, `https://example.invalid/terrain-builder`, est un emplacement provisoire à ne jamais livrer). `--require-signed` fait échouer le contrôle du paquet si un fichier programme n'est pas signé. Un paquet signé diffère octet par octet d'une fabrication à l'autre (chaque signature porte une heure) ; la fabrication de développement non signée est reproductible.

**Sur GitHub (sans ordinateur à vous).** `.github/workflows/release.yml` fabrique sur un exécuteur GitHub avec la voie jsign. Dans le dépôt : *Settings > Secrets and variables > Actions*. **Secrets** : `TERRA_SIGN_PFX_BASE64` (votre fichier PKCS#12 en base64 : `base64 -w0 cert.p12`) **ou** `TERRA_SIGN_KEYSTORE_NAME`, `TERRA_SIGN_STOREPASS`, et au besoin `TERRA_SIGN_ALIAS`, `TERRA_SIGN_KEYPASS`, `TERRA_SIGN_CERTFILE_BASE64`. **Variables** : `MANIFEST_URL` et, au besoin, `TERRA_SIGN_STORETYPE`, `TERRA_SIGN_TIMESTAMP_URL`. Puis *Actions > Release package > Run workflow*. Le travail s'arrête avant la fabrication, avec un message, s'il manque quelque chose. Le rédacteur n'a pas pu l'exécuter : considérez la première exécution comme un test.

## 6. Comment savoir que cela a marché, et ce que vous verrez

1. La fin de la fabrication dit `signing: the signing command ran on N file(s) and each passed its verify step`.
2. `terra package check dist/terrain-builder-<version>-rh8_0-any.yak` affiche `P13 ... all N program files carry an Authenticode signature` (avant la signature : `N of N program files are not signed`). `signing.json` dans le paquet liste chaque fichier `signed`. Cela lit les fichiers eux-mêmes ; rien n'est « signé » parce qu'un script l'a dit.
3. Sous Windows : clic droit sur `TerrainBuilder.rhp` > *Propriétés* > *Signatures numériques* : votre nom et l'horodatage ; ou `signtool verify /pa TerrainBuilder.rhp` ; ou en PowerShell `Get-AuthenticodeSignature .\TerrainBuilder.rhp`.
4. Dans Rhino, `TerrainAbout` affiche une ligne *Signature du code :* qui dit combien de fichiers portent une signature.
5. Sur un ordinateur qui applique App Control ou dont Smart App Control est actif, refaites les étapes CO-20 à CO-23 de `docs/RHINO_VERIFICATION.md`. **C'est la seule réponse à « cet ordinateur l'accepte-t-il ».** Si le certificat est public et valide, le résultat habituel est que Rhino charge le plug-in ; si la stratégie d'une organisation ne liste pas votre éditeur, son administrateur doit ajouter une règle de signataire pour votre certificat (`docs/APP_CONTROL.md`, option 1).

Aussi : le certificat expire (souvent après un à trois ans) ; grâce à l'horodatage, les fichiers signés pendant sa validité restent valables, mais les nouvelles fabrications demandent le certificat renouvelé. Gardez les clés et les mots de passe hors du dépôt et hors du paquet.
