#!/usr/bin/env python3
"""Writes the rows FFIXW-nn of docs/traceability_expansion.json (fix round W, the independent review of the release and install path): each finding names the tests of tests/Terra.Tests.Unit/FixW that settle it.
Idempotent: rows whose id starts with FFIXW- are replaced; the script fails when a test of the folder is named by no row. Run from the repository root:  python3 tools/fixw/gen_traceability.py"""
import json, re, glob

TESTDIR = 'tests/Terra.Tests.Unit/FixW'
tests = {}
for f in sorted(glob.glob(TESTDIR + '/*.cs')):
    text = open(f, encoding='utf-8').read()
    pos = [(m.start(), m.group(1)) for m in re.finditer(r'(?:public|internal)\s+(?:sealed\s+)?class\s+(\w+)', text)]
    for m in re.finditer(r'\[(?:\w*Fact|Theory)(?:\([^\]]*\))?\]\s*public\s+(?:async\s+)?(?:Task|void)\s+(\w+)\s*\(', text):
        owner = [c for p, c in pos if p < m.start()][-1]
        tests.setdefault(owner, []).append(m.group(1))


def full(cls, name):
    return 'Terra.Tests.FixW.%s.%s' % (cls, name)


def allof(cls):
    return [full(cls, n) for n in tests.get(cls, [])]


def some(cls, names):
    missing = [n for n in names if n not in tests.get(cls, [])]
    assert not missing, (cls, missing)
    return [full(cls, n) for n in names]


R = []


def row(i, feature, names):
    R.append({'id': 'FFIXW-%02d' % i, 'module': 'FIX-W', 'feature': feature, 'tests': sorted(set(names))})


F, N, S, SIG, D = 'FixWFolderTests', 'FixWRuntimeNoticeTests', 'FixWScriptTests', 'FixWSigningTests', 'FixWDocsTests'
row(1, 'QC9-01: terra package check-folder reads SHA256SUMS.txt (every listed file present with its hash, no unlisted file, a line that is not a checksum line or names a path outside the folder is refused), requires every file a package holds (the licence, the plug-in libraries of the three layouts, the documents), compares the hash of SHA256SUMS.txt with a value from outside, and refuses each mutation of the review; the required lists equal the projects and the ship list; the Windows checksum how-to is in both guides',
    allof(F) + some(D, ['TheGuidesTellAWindowsUserHowToCheckTheChecksums_AndWhatTheCheckCannotDo']))
row(2, 'QC9-02: the licence texts of the .NET runtime inside terra.exe ship with the package (copied from the runtime package the publish used, with the SBOM pointing at them and recording their hash), every section of the runtime notice has a row in THIRD-PARTY-NOTICES.md, every assembly inside terra.exe is ours or covered by the runtime notice', allof(N))
row(3, 'QC9-03: the guides say what Windows may show for a downloaded zip (Mark of the Web, SmartScreen, Unblock before extracting, installing through Rhino, what a signature changes), in both languages, and that the authors never saw the dialogs; owner step CO-96',
    some(D, ['TheGuidesSayWhatWindowsMayShowForADownloadedZip_InBothLanguages_AndThatNobodySawIt']))
row(4, 'QC9-04: docs/SIGNING_SETUP.md takes a non-expert on Windows to a signed package: the routes and who each is for, the GitHub workflow with the exact secrets and variables (every one the workflow reads is documented), the certificate options and costs said to be approximate, the assistant route, the Windows PC prerequisites and scripts/package.ps1, WSL removed as a route, what was and was not tested; the workflow is pinned, least-privilege and runs on Windows too; its shell steps run in six scenarios; the Artifact Signing route and the PKCS#12 routes are exercised end to end against throwaway keys and a local stand-in',
    some(D, ['TheSigningSetUp_GivesANonExpertTheRoutes_InBothLanguages_WithTheSameSections', 'TheBuildPrerequisitesAreListed_AndWslIsNoLongerARoute', 'EverySecretAndVariableTheWorkflowReads_IsDocumentedInTheSigningSetUp', 'TheWorkflow_PinsEveryAction_KeepsSecretsOutOfTheShellText_AndGivesWriteAccessToTheReleaseJobOnly', 'TheWorkflowPassesActionlint_AndItsShellStepsPassShellcheckWhenThatIsInstalled', 'TheScriptsAreShellcheckClean', 'TheWindowsEntryPoint_ChecksItsPrerequisitesAndNamesWhereToGetEach_AndNeverUsesTheWslBash'])
    + some(S, ['TheSigntoolRoute_RunsTheDocumentedCommandLine_WithTheToolFoundByName', 'TheDryRunOnItsOwn_StopsBeforeAnyBuild_AndSaysWhatIsMissing', 'TheAzureTokenRequest_SendsTheFormFields_ReadsTheToken_AndRefusesWhatIsWrong', 'TheEndToEndSigningTest_NowAlsoCoversAThrowawayAuthority_AndTheArtifactSigningRouteAgainstAStandIn', 'TheShellStepsOfTheWorkflow_RunInSixScenarios_WithoutLeakingASecret', 'TheSearchForPython_SkipsTheStoreStub_AndStopsWithAPlainMessageWhenThereIsNone', 'TheZipIsTheSameBytesEveryRun_KeepsTheExecutableBitOfTerra_AndIsCheckedWithoutUnzip', 'ACheckOfTheZipAndOfTheListOfChecksums_FindsEveryMutation', 'PackageSh_UsesNeitherZipNorUnzipNorSha256sumNorTouch']))
row(5, 'QC9-05: the address a release may carry is https, a real host name with a dot, not a number, not a name reserved for examples or local use (case does not matter); package.sh stops before any build for each address the review found accepted',
    some(S, ['TheReleaseAddressRule_RefusesWhatTheReviewFound_AndAcceptsARealProjectPage', 'PackageSh_StopsBeforeAnyBuild_ForTheAddressesTheReviewFoundAccepted']))
row(6, 'QC9-06: docs/APP_CONTROL.md writes no count of assemblies that the build can contradict; the check prints the measured numbers (note F10)', some(D, ['TheAppControlPage_NoLongerWritesNumbersThatTheBuildCanContradict']))
row(7, 'QC9-07: the scripts and the guide say exactly what reading a signature back verifies (digest, the signature calculation with the signer\'s public key, the chain inside the block, expiry) and what it does not (trust, revocation, the time of the timestamp); the reader does these checks and is tested on throwaway-signed files and on the ten libraries Microsoft signed',
    allof(SIG))
row(8, 'QC9-08: the jsign route gives passwords through jsign\'s env: syntax and never on a command line; the Azure token request keeps its secret out of every command line and log', some(S, ['TheJsignRoute_GivesPasswordsThroughTheEnvironment_NeverOnTheCommandLine']))
row(9, 'QC9-09: no shipped document carries an internal id (a QC, audit or finding number, or the name of a fix round)', some(D, ['NoShippedDocumentCarriesAnInternalId_AFindingNumber_OrTheNameOfAFixRound', 'ThePackageTextsGeneratedForTheRoot_ReadmeAndManifest_CarryNoInternalIdEither']))
row(10, 'QC9-10: the two Rhino risks (yak install of a file on disk; the net7.0 and net8.0 folders with one plug-in identity) are named in both guides and have an owner step (CO-97) that says what to send back', some(D, ['TheTwoRhinoRisksAreNamedInTheGuidesAndHaveOwnerSteps_InBothLanguages']))

doc = json.load(open('docs/traceability_expansion.json', encoding='utf-8'))
doc['rows'] = [r for r in doc['rows'] if not r['id'].startswith('FFIXW-')] + R
open('docs/traceability_expansion.json', 'w', encoding='utf-8', newline='\n').write(json.dumps(doc, indent=1, ensure_ascii=False) + '\n')
used = {t for r in R for t in r['tests']}
allt = {full(c, n) for c, ns in tests.items() for n in ns}
print(len(R), 'rows;', len(allt), 'tests;', 'not named:', sorted(allt - used))
assert allt == used, 'every test of the round must be named by a row'
