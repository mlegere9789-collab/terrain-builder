#!/usr/bin/env python3
"""Appends (or replaces) the FFIXN-nn rows of docs/traceability_expansion.json: the tests of fix round N (acceptance thresholds, the independent numpy reference, the plan traceability
gate, the SBOM, the signing plumbing and the differential suite in the solution). The rest of the file is left byte for byte as it is.   python3 scripts/gen_fixn_traceability.py"""
import json, os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PATH = os.path.join(ROOT, "docs", "traceability_expansion.json")
N = "Terra.Tests.FixN."

ROWS = [
    ("FFIXN-01", "Plan 10.3 acceptance thresholds as numbers in one shared file (memory +/-20 %, time +/-30 %, adaptive faces +/-15 %, cancel 1 s, exponent 1.25) with judging functions and a scaling criterion that can fail", ["AcceptanceThresholdTests.TheBudgetsAreTheNumbersOfSection103", "AcceptanceThresholdTests.TheScalingCriterionCanFail"]),
    ("FFIXN-02", "Estimates against the build, on the real tutorial terrain and a synthetic terrain: exact-grid faces exact and memory within 20 %; the calibrated time estimates within 30 % judged in a fresh process (one miss in five tolerated, and nothing judged when other work disturbed the measurement)", ["AcceptanceThresholdTests.ExactGridEstimatesMeetTheBudgetsOfSection103", "AcceptanceThresholdTests.CalibratedTimeEstimatesHoldInAFreshProcess"]),
    ("FFIXN-03", "Adaptive-mesh estimates against the build: live face estimate within 15 % in every case, calibrated faces and memory within the plan's bounds except the two recorded misses, which cannot get worse", ["AcceptanceThresholdTests.AdaptiveEstimatesMeetTheBudgetsOfSection103"]),
    ("FFIXN-04", "Cancellation latency: a verified build of a large grid stops within one second (median of four cancel moments, the slowest within three), and a cancel requested before the build stops it at the first checkpoint", ["AcceptanceThresholdTests.CancellationStopsABuildWithinOneSecond", "AcceptanceThresholdTests.ACancelRequestedBeforeTheBuildStopsItAtTheFirstCheckpoint"]),
    ("FFIXN-05", "Scalability: no stage worse than n log n at 62,500 to 1,000,000 nodes, and a streamed 36-million-node mosaic counted exactly in constant memory (plan GD8 at CI size; the benchmark project runs 100 and 576 million)", ["AcceptanceThresholdTests.NoStageIsWorseThanNLogNAtTheCiSizes", "AcceptanceThresholdTests.AStreamedMosaicOfThirtySixMillionNodesIsCountedExactly"]),
    ("FFIXN-06", "The benchmark project tests/Terra.Bench is in the solution, runs from dotnet run, exits 3 when a budget is breached, and shares its budgets file with the unit tests", ["AcceptanceThresholdTests.TheBenchProjectIsInTheSolutionAndSharesTheBudgets"]),
    ("FFIXN-07", "The independent numpy reference checks itself against hand-computed values and shares no code with Terra (imports only numpy and the standard library)", ["RefPyTests.TheReferenceChecksItselfAgainstHandComputedValues", "RefPyTests.TheReferenceSharesNoCodeWithTerra"]),
    ("FFIXN-08", "Terra's command-line output equals the independent numpy reference on synthetic fixtures in three frames: mosaic placement, tile-order independence, nodata census, solid topology, vertex fidelity, volume, contour lengths, profile heights and section areas", ["RefPyTests.TerraAgreesWithTheIndependentNumpyReferenceOnSyntheticFixtures"]),
    ("FFIXN-09", "Fault injection (a shifted mosaic, a vertex 1 mm too high, a flipped face, a contour 1 % too long, a profile point 1 cm off) is caught by the check that targets it; an unknown injection or a missing tool is an error", ["RefPyTests.TheComparisonCatchesEveryInjectedFault", "RefPyTests.AnUnknownInjectionOrAMissingToolIsAnError"]),
    ("FFIXN-10", "With no Python 3 and numpy the reference tests are skipped with a message that says what to install; the README explains the reference in English and French", ["RefPyTests.WithoutPythonTheSkipMessageSaysWhatToInstall", "RefPyTests.TheReadmeExplainsHowToRunItInEnglishAndFrench"]),
    ("FFIXN-11", "Plan traceability gate (plan 10.6): all 174 feature IDs in docs/traceability.json, each with priority equal to the plan's, every named test and owner-run step exists, every [M] requirement has a test or an explicit owner-run Rhino step, no silent hole", ["PlanTraceabilityGateTests.EveryRequirementOfThePlanHasATestOrAnOwnerRunStepAndEveryNameExists", "PlanTraceabilityGateTests.EveryNewOwnerRunStepIsUsedByARequirement"]),
    ("FFIXN-12", "The plan traceability gate reports every kind of fault (ghost test, ghost step, wrong priority, missing or duplicated ID, a basis that claims more than the names say, a silent hole), accepts tests attached later through rows, and the matrix and its summary page are what the generator writes", ["PlanTraceabilityGateTests.TheGateFindsEveryKindOfFault", "PlanTraceabilityGateTests.TheMatrixIsWhatTheGeneratorWrites", "PlanTraceabilityGateTests.TheSummaryPageSaysWhatTheMatrixSays"]),
    ("FFIXN-13", "Tests of plan features that had none: the headless self-test passes (Q-09) and the known-answer library passes (Q-10)", ["PlanCoverageTests.TheBuiltInSelfTestPassesOnThePlansAnalyticSurfaces", "PlanCoverageTests.TheKnownAnswerLibraryPassesOnItsAnalyticSurfaces"]),
    ("FFIXN-14", "The SBOM is CycloneDX 1.5 and lists every program file with name, version, SHA-256, licence and purpose, the notices' libraries and data without hash, deterministically; a shipped third-party file the notices do not describe stops the build", ["SbomTests.EveryProgramFileHasNameVersionHashLicenceAndPurposeInACycloneDx15Document", "SbomTests.ASharedThirdPartyFileThatTheNoticesDoNotDescribeStopsTheBuild"]),
    ("FFIXN-15", "Every project of the solution and every support library copied next to the net48 plug-in is described for the SBOM; package.sh makes the SBOM after signing and before the checksums", ["SbomTests.EveryProjectOfTheSolutionAndEveryShippedSupportLibraryIsDescribed", "SbomTests.PackageShMakesTheSbomAfterSigningAndBeforeTheChecksums"]),
    ("FFIXN-16", "terra package check verifies the SBOM against the files of the .yak and the .rhi (P15, P16), the offline folder check verifies it both ways and requires it in SHA256SUMS.txt (F12-F14)", ["SbomTests.TheCheckerAcceptsAGoodSbomAndNamesEachFault", "SbomTests.ThePackageCarriesTheSbomListedInItsChecksumsAndTheCheckVerifiesIt", "SbomTests.TheOfflineFolderCheckRequiresTheSbomAndItsPlaceInTheChecksums"]),
    ("FFIXN-17", "package.sh --release refuses to run without a real https manifest address (the placeholder is refused, also from TERRA_MANIFEST_URL) and --require-signed refuses an unsigned release before anything is built; the developer build keeps the flagged placeholder and says so", ["SigningAndReleaseTests.ReleaseModeRefusesToRunWithoutARealManifestAddress", "SigningAndReleaseTests.TheDeveloperBuildKeepsTheFlaggedPlaceholderAndSaysSo"]),
    ("FFIXN-18", "The three signing routes (signtool, artifact-signing, jsign) build their documented command lines with timestamps, the dry run fails in plain words on a missing variable, a wrong route, a broken command and a command that claims to sign without signing; the guide is bilingual and linked", ["SigningAndReleaseTests.EachRouteBuildsTheDocumentedCommandLines", "SigningAndReleaseTests.TheDryRunFailsInPlainWordsBeforeAnythingIsBuilt", "SigningAndReleaseTests.ADocumentedRouteNeverMentionsASecretValueAndDocsAreInBothLanguages"]),
    ("FFIXN-19", "The throwaway file of the dry run is a valid unsigned PE file, the signing record is read from the files and a made-up signature block is not believed by the verifier", ["SigningAndReleaseTests.TheThrowawayFileOfTheDryRunIsAValidUnsignedPeFile", "SigningAndReleaseTests.TheSigningRecordIsReadFromTheFilesNotFromAClaim"]),
    ("FFIXN-20", "End to end with a throwaway self-signed certificate and a local timestamp server: jsign signs .dll, .rhp, .gha and .exe, third-party files stay unsigned, tampering and a wrong password are caught (skipped with a reason when Java or the jsign jar is absent)", ["SigningAndReleaseTests.TheJsignRouteSignsDllRhpGhaAndExeWithAThrowawayCertificate"]),
    ("FFIXN-21", "The differential suite is part of Terrain.sln, writes nothing into the repository and skips with a plain message when the recovered 1.0.0 binaries are absent", ["DifferentialSuiteTests.TheDifferentialSuiteIsPartOfTheSolution", "DifferentialSuiteTests.TheDifferentialSuiteWritesNothingIntoTheRepositoryAndEveryTestCanSkip", "DifferentialSuiteTests.WithoutTheOriginalBinariesTheSuiteSkipsWithAPlainMessageAndFailsNothing"]),
]


def block(r):
    i, feat, tests = r
    t = ",\n".join('    "%s"' % (N + x) for x in tests)
    return '  {\n   "id": "%s",\n   "module": "FIX-N",\n   "feature": %s,\n   "tests": [\n%s\n   ]\n  }' % (i, json.dumps(feat, ensure_ascii=False), t)


def main():
    s = open(PATH, encoding="utf-8").read()
    # remove an earlier FFIXN block (re-run), then append
    s = re.sub(r',\n  \{\n   "id": "FFIXN-\d+",.*?\n   \]\n  \}', "", s, flags=re.S)
    nl = "\n" if s.endswith("\n") else ""
    tail = "\n ]\n}" + nl
    assert s.endswith("  }" + tail), "unexpected end of docs/traceability_expansion.json"
    s = s[: -len(tail)] + ",\n" + ",\n".join(block(r) for r in ROWS) + tail
    json.loads(s)
    open(PATH, "w", encoding="utf-8", newline="\n").write(s)
    print("%d rows FFIXN" % len(ROWS))


if __name__ == "__main__":
    main()
