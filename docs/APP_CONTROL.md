# Terrain Builder and App Control for Business (signed code)

This page is for the person who installs Terrain Builder and for the IT administrator who manages that computer. It is written to be honest about what is known and what is not. English first, French below.

## 1. The situation

Some computers run **App Control for Business** (the new name of Windows Defender Application Control, WDAC) in *enforced* mode, and some also use AppLocker or Smart App Control. On such a computer Windows only loads programs and libraries that the policy allows: usually code signed by Microsoft or by a publisher the administrator trusts, plus anything the administrator added by hand (a signer rule, a file hash, a file path). Rhino loads plug-ins as .NET libraries (`.rhp`, `.gha`, `.dll`), and a library that the policy does not allow is refused when Rhino or the plug-in tries to load it.

**Terrain Builder's files are not signed.** A package built by `scripts/package.sh` without a signing command carries no Authenticode signature on `TerrainBuilder.rhp`, `TerrainBuilder.Gh.gha`, the `Terra.*.dll` libraries or the `terra` command-line tool. We cannot create a certificate that your policy trusts: only your organisation can say which publishers it trusts.

What we do **not** know: what the policy on your computer allows. We have never run Terrain Builder on a computer that enforces such a policy, so everything below about Windows is a pointer to check, not something we have seen happen.

## 2. What Terrain Builder does about it

- **Signing hook.** `scripts/package.sh` calls `scripts/sign_binaries.sh`. Set `TERRA_SIGN_CMD` to your signing command (for example `signtool sign /fd SHA256 /a /tr http://timestamp.digicert.com /td SHA256 {file}`, or an `osslsigncode` line) and every Terrain Builder file is signed before the checksums and the packages are made. `{file}` is replaced by the file; without it the path is added at the end. `TERRA_VERIFY_CMD` (for example `signtool verify /pa {file}`) is run after each signing and stops the build when it fails. The third-party libraries that ship next to ours (`System.*`, `Microsoft.*` ...) are never re-signed. Run it on the computer that holds the certificate.
- **The package says whether it is signed.** The package builder reads the files themselves and writes `signing.json` into the `.yak` and the `.rhi`: for each Terrain Builder file, `signed` (a signature block is attached) or `unsigned`. `terra package check` repeats the reading and reports **P13** (how many files are unsigned, or that all carry a signature) and **P12 (error)** if `signing.json` says something the files do not. Nothing is ever called "signed" because a script said so. Even "signed" only means that a signature block is attached: whether it is valid, and whether your policy trusts it, is for `signtool verify /pa` and for the policy owner.
- **A diagnostic when loading fails.** If Windows refuses a library, Rhino shows a message from Terrain Builder (English or French) that names the file, says that a security policy is the likely cause, and writes a short report (`%LOCALAPPDATA%\TerrainBuilder\startup-report.txt`) with the files and their signature state, the Event Viewer places to look and what to ask for. The diagnostic uses only the base class library, so it can run even when the other Terrain Builder libraries are the ones that were refused. If the plug-in loaded but its files are unsigned, the report is written quietly and `TerrainAbout`, `TerrainSelfTest` and the command `TerrainDiagnose` show a one-line summary and the report. Limit: if Windows refuses the library that holds the plug-in class itself, Rhino fails before any Terrain Builder code can run and only Rhino's own message appears; the report can then be made afterwards with `terra package diagnose <folder>` (section 5).
- **No tricks.** Terrain Builder does not generate code at run time, does not load assemblies from memory, does not unpack native libraries and does not try to get around a policy. The source was checked for this (section 6).

## 3. Your options

1. **Ask your IT administrator for a supplemental policy** that allows Terrain Builder. The usual shape is a **signer rule** for a code-signing certificate that your organisation trusts, added to the base policy as a *supplemental App Control policy* (if the base policy allows supplemental policies). A rule for each file's **hash** also works but must be redone for every new build. A **file path** rule is possible only for locations that ordinary users cannot write to, and is the administrator's decision. Send the administrator the report of section 5.
2. **Sign the files with your own certificate** (a code-signing certificate from your organisation's certificate authority or from a commercial one), with `TERRA_SIGN_CMD`, and ask the administrator to trust that signer (option 1). This is the choice that survives updates: a new version signed by the same certificate needs no new rule.
3. **Ask for audit mode first** if the administrator is unsure what would be blocked: in audit mode nothing is refused and the policy writes events saying what *would* have been.
4. Do **not** switch the policy off yourself or look for a way around it. It is there for a reason, and the package is built to work with it, not against it.

## 4. Where Windows may say why (pointers to check)

Event Viewer, **Applications and Services Logs > Microsoft > Windows > CodeIntegrity > Operational**. Look for events **3076** and **3077** (a file did not meet the policy: allowed because the policy is in audit mode / blocked) and **3033** and **3034** (the signing-level requirements were not met). The event names the file and the policy. AppLocker writes to **Applications and Services Logs > Microsoft > Windows > AppLocker**. We do not promise that any of these events will appear on your computer; their wording changes between Windows versions.

## 5. What to send back

Rhino 8, the command `TerrainDiagnose` (or, when Rhino cannot load the plug-in, `terra package diagnose <the folder of TerrainBuilder.rhp>`): the report text. If Rhino reports that the plug-in could not be loaded: the exact message, the file `startup-report.txt` if it exists, and the Event Viewer entries of section 4 for the time of the failure. The steps are in `docs/RHINO_VERIFICATION.md` (CO-20 to CO-23).

## 6. Dynamic code, native code: what the source does

Checked in `src` (the sweep is a test, `AppControlSweepTests`): no `System.Reflection.Emit`, no `Assembly.Load(byte[])`, no `Expression.Compile` or other run-time code generation, no `XmlSerializer` (it generates assemblies when it runs), no `RegexOptions.Compiled` (it compiles the pattern to IL; the one use was replaced by an interpreted pattern), no embedded or unpacked native libraries and no `NativeLibrary`. The only native calls are the Windows function `GlobalMemoryStatusEx` (memory size) and the Windows Shell to open a document. `System.Text.Json` runs in its reflection mode, which does not write assemblies. `Process.Start` runs only `yak.exe` (signed by McNeel) and opens reports or manuals with the Windows Shell. The `terra` tool and the plug-in load their own libraries by name from their own folder.

---

# Terrain Builder et App Control for Business (code signé)

Cette page s'adresse à la personne qui installe Terrain Builder et à l'administrateur informatique qui gère l'ordinateur. Elle dit honnêtement ce qui est connu et ce qui ne l'est pas.

## 1. La situation

Certains ordinateurs exécutent **App Control for Business** (nouveau nom de Windows Defender Application Control, WDAC) en mode *appliqué*, et certains utilisent aussi AppLocker ou Smart App Control. Sur un tel ordinateur, Windows ne charge que les programmes et bibliothèques que la stratégie autorise : en général du code signé par Microsoft ou par un éditeur auquel l'administrateur fait confiance, plus ce que l'administrateur a ajouté à la main (une règle de signataire, une empreinte de fichier, un chemin). Rhino charge les plug-ins comme des bibliothèques .NET (`.rhp`, `.gha`, `.dll`) ; une bibliothèque que la stratégie n'autorise pas est refusée quand Rhino ou le plug-in essaie de la charger.

**Les fichiers de Terrain Builder ne sont pas signés.** Un paquet fabriqué par `scripts/package.sh` sans commande de signature ne porte aucune signature Authenticode sur `TerrainBuilder.rhp`, `TerrainBuilder.Gh.gha`, les bibliothèques `Terra.*.dll` ni l'outil en ligne de commande `terra`. Nous ne pouvons pas créer un certificat que votre stratégie approuve : seule votre organisation sait quels éditeurs elle approuve.

Ce que nous **ne savons pas** : ce que la stratégie de votre ordinateur autorise. Nous n'avons jamais exécuté Terrain Builder sur un ordinateur qui applique une telle stratégie ; tout ce qui suit sur Windows est une piste à vérifier, pas quelque chose que nous avons vu se produire.

## 2. Ce que fait Terrain Builder

- **Crochet de signature.** `scripts/package.sh` appelle `scripts/sign_binaries.sh`. Définissez `TERRA_SIGN_CMD` avec votre commande de signature (par exemple `signtool sign /fd SHA256 /a /tr http://timestamp.digicert.com /td SHA256 {file}`, ou une ligne `osslsigncode`) : chaque fichier de Terrain Builder est signé avant les sommes de contrôle et les paquets. `{file}` est remplacé par le fichier ; sans lui, le chemin est ajouté à la fin. `TERRA_VERIFY_CMD` (par exemple `signtool verify /pa {file}`) est exécuté après chaque signature et arrête la fabrication en cas d'échec. Les bibliothèques tierces livrées à côté (`System.*`, `Microsoft.*` ...) ne sont jamais re-signées. À exécuter sur l'ordinateur qui détient le certificat.
- **Le paquet dit s'il est signé.** Le constructeur de paquet lit les fichiers eux-mêmes et écrit `signing.json` dans le `.yak` et le `.rhi` : pour chaque fichier de Terrain Builder, `signed` (un bloc de signature est attaché) ou `unsigned`. `terra package check` refait la lecture et signale **P13** (combien de fichiers ne sont pas signés, ou que tous portent une signature) et **P12 (erreur)** si `signing.json` dit autre chose que les fichiers. Rien n'est jamais appelé « signé » parce qu'un script l'a dit. Même « signé » veut seulement dire qu'un bloc de signature est attaché : sa validité, et la confiance que votre stratégie lui accorde, relèvent de `signtool verify /pa` et du responsable de la stratégie.
- **Un diagnostic quand le chargement échoue.** Si Windows refuse une bibliothèque, Rhino affiche un message de Terrain Builder (français ou anglais) qui nomme le fichier, dit qu'une stratégie de sécurité est la cause probable, et écrit un court rapport (`%LOCALAPPDATA%\TerrainBuilder\startup-report.txt`) avec les fichiers et leur état de signature, les endroits de l'Observateur d'événements à regarder et ce qu'il faut demander. Le diagnostic n'utilise que la bibliothèque de classes de base : il peut s'exécuter même quand ce sont les autres bibliothèques de Terrain Builder qui ont été refusées. Si le plug-in s'est chargé mais que ses fichiers ne sont pas signés, le rapport est écrit discrètement, et `TerrainAbout`, `TerrainSelfTest` et la commande `TerrainDiagnose` montrent un résumé d'une ligne et le rapport. Limite : si Windows refuse la bibliothèque qui contient la classe du plug-in elle-même, Rhino échoue avant que du code de Terrain Builder puisse s'exécuter et seul le message de Rhino apparaît ; le rapport peut alors être fait après coup avec `terra package diagnose <dossier>` (section 5).
- **Pas de ruse.** Terrain Builder ne génère pas de code à l'exécution, ne charge pas d'assemblage depuis la mémoire, ne décompresse pas de bibliothèque native et n'essaie pas de contourner une stratégie. Le source a été vérifié sur ce point (section 6).

## 3. Vos options

1. **Demandez à votre administrateur une stratégie supplémentaire** qui autorise Terrain Builder. La forme habituelle est une **règle de signataire** pour un certificat de signature de code que votre organisation approuve, ajoutée à la stratégie de base comme *stratégie App Control supplémentaire* (si la stratégie de base accepte les stratégies supplémentaires). Une règle d'**empreinte** par fichier marche aussi mais est à refaire pour chaque nouvelle version. Une règle de **chemin** n'est possible que pour des emplacements où les utilisateurs ordinaires ne peuvent pas écrire, et relève de l'administrateur. Envoyez-lui le rapport de la section 5.
2. **Signez les fichiers avec votre propre certificat** (un certificat de signature de code de l'autorité de certification de votre organisation ou d'une autorité commerciale), avec `TERRA_SIGN_CMD`, et demandez à l'administrateur d'approuver ce signataire (option 1). C'est le choix qui résiste aux mises à jour : une nouvelle version signée par le même certificat n'exige pas de nouvelle règle.
3. **Demandez d'abord le mode audit** si l'administrateur ne sait pas ce qui serait bloqué : en mode audit rien n'est refusé et la stratégie écrit des événements disant ce qui *aurait été* refusé.
4. Ne **désactivez pas** la stratégie vous-même et ne cherchez pas à la contourner. Elle existe pour une raison, et le paquet est fait pour fonctionner avec elle, pas contre elle.

## 4. Où Windows peut dire pourquoi (pistes à vérifier)

Observateur d'événements, **Journaux des applications et des services > Microsoft > Windows > CodeIntegrity > Operational**. Cherchez les événements **3076** et **3077** (un fichier ne respecte pas la stratégie : autorisé parce que la stratégie est en mode audit / bloqué) et **3033** et **3034** (les niveaux de signature exigés ne sont pas atteints). L'événement nomme le fichier et la stratégie. AppLocker écrit dans **Journaux des applications et des services > Microsoft > Windows > AppLocker**. Nous ne promettons pas que l'un de ces événements apparaîtra sur votre ordinateur ; leur libellé change selon les versions de Windows.

## 5. Quoi renvoyer

Rhino 8, la commande `TerrainDiagnose` (ou, quand Rhino ne peut pas charger le plug-in, `terra package diagnose <dossier de TerrainBuilder.rhp>`) : le texte du rapport. Si Rhino signale que le plug-in n'a pas pu être chargé : le message exact, le fichier `startup-report.txt` s'il existe, et les entrées de l'Observateur d'événements de la section 4 à l'heure de l'échec. Les étapes sont dans `docs/RHINO_VERIFICATION.md` (CO-20 à CO-23).

## 6. Code dynamique, code natif : ce que fait le source

Vérifié dans `src` (le balayage est un test, `AppControlSweepTests`) : pas de `System.Reflection.Emit`, pas de `Assembly.Load(byte[])`, pas de `Expression.Compile` ni autre génération de code à l'exécution, pas de `XmlSerializer` (il génère des assemblages à l'exécution), pas de `RegexOptions.Compiled` (il compile le motif en IL ; le seul emploi a été remplacé par un motif interprété), pas de bibliothèque native intégrée ou décompressée, pas de `NativeLibrary`. Les seuls appels natifs sont la fonction Windows `GlobalMemoryStatusEx` (taille de la mémoire) et le Shell Windows pour ouvrir un document. `System.Text.Json` fonctionne en mode réflexion, qui n'écrit pas d'assemblage. `Process.Start` ne lance que `yak.exe` (signé par McNeel) et ouvre les rapports ou manuels avec le Shell Windows. L'outil `terra` et le plug-in chargent leurs propres bibliothèques par nom depuis leur propre dossier.
