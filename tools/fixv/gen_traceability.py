#!/usr/bin/env python3
"""Writes the rows FFIXV-nn of docs/traceability_expansion.json (fix round V, QC-12): each area of the review names the tests of tests/Terra.Tests.Unit/FixV that settle it.
Idempotent: rows whose id starts with FFIXV- are replaced. Run from the repository root:  python3 tools/fixv/gen_traceability.py"""
import json, re, glob

TESTDIR = 'tests/Terra.Tests.Unit/FixV'
tests = {}
for f in sorted(glob.glob(TESTDIR + '/*.cs')):
    text = open(f, encoding='utf-8').read()
    pos = [(m.start(), m.group(1)) for m in re.finditer(r'(?:public|internal)\s+(?:sealed\s+)?class\s+(\w+)', text)]
    for m in re.finditer(r'\[(Fact|Theory)[^\]]*\]((?:\s*(?://[^\n]*)?\s*\[[^\]]*\])*)\s*(?://[^\n]*)?\s*public\s+(?:async\s+)?(?:Task|void)\s+(\w+)\s*\(', text):
        owner = [c for p, c in pos if p < m.start()][-1]
        tests.setdefault(owner, []).append(m.group(3))

def full(cls, name):
    return 'Terra.Tests.FixV.%s.%s' % (cls, name)

def allof(cls):
    return [full(cls, n) for n in tests.get(cls, [])]

def some(cls, names):
    missing = [n for n in names if n not in tests.get(cls, [])]
    assert not missing, (cls, missing)
    return [full(cls, n) for n in names]

R = []
def row(i, feature, names):
    R.append({'id': 'FFIXV-%02d' % i, 'module': 'FIX-V', 'feature': feature, 'tests': sorted(set(names))})

P = 'FixVProductTests'
D = 'FixVDocsTests'
row(1, 'QC12-01: the network statement is generated from ALL the hosts the code can contact (the national height-grid host included), every host literal of the source is in it or on a reviewed list of addresses that are not contacted, every place that creates an HTTP client is reviewed, the README and START_HERE name every host, and the counts say what they count', allof('FixVNetworkStatementTests'))
row(2, 'QC12-02 to QC12-05: the steps that expected a message the product does not write (a coordinate system said not to be implemented, a place refused that the parser reads, an offline climate guessed from the latitude, a tutorial offer called Later) say what the product does; the offer is neutral',
    some(P, ['TheTextsOfTheAp3StepAreWhatTheParserDoes', 'TheGuidesNoLongerSayThatAnImplementedCoordinateSystemIsNot', 'TheOfflineClimateTextIsTheWorldMapTextAndTheStepExpectsIt', 'TheTutorialOfferIsNeutralAndNamesItsRealOptionsAndTheStepsUseThem']))
row(3, 'QC12-06: every label quoted in a guide (four guides, two languages) is a string of the interface in that language or is on a reviewed list; the French guides quote no English message and name the French option names; every command, option and setting named exists', allof('FixVGuideLabelTests'))
row(4, 'QC12-07: terra sample writes the data that the steps name (a gap, a seam, two coordinate systems, feet, a height system, buildings, an old job, a real COPC file, city LiDAR of five places), the files are the cases the steps describe, and the guides name exactly these files', allof('FixVSampleTests'))
row(5, 'QC12-08: the city layers are under Terrain Builder::City everywhere (code, tests, natural-language groups, guides); a document with the old spelling is found by the layer groups and migrated by a tested plan',
    some(P, ['TheCityLayersAreUnderTerrainBuilderCityEverywhere', 'LayersNamedWithTheOldSpellingAreFoundAndPlannedForTheNewOne']))
row(6, 'QC12-09, QC12-15, QC12-16: shipped documents point only at shipped documents, carry no test count and no record of the rounds that made them, and the 1.0.0 documents use examples of several countries',
    some(D, ['EveryDocumentThatAShippedDocumentPointsAtShipsToo', 'ShippedDocumentsCarryNoTestCountNoTestFolderAndNoRecordOfTheRoundsThatMadeThem', 'TheShippedDocumentsOfThe100TreeUseExamplesOfSeveralCountries']))
row(7, 'QC12-10: the French guides use no-break spaces before : ; ? ! and inside guillemets', some(D, ['TheFrenchGuidesUseTheNoBreakSpacesOfFrenchTypography']))
row(8, 'QC12-12 and QC12-13: the command-line help says what the commands do now (download, package, height), the prose of a usage line is in the language of the run, the examples of terra do that were listed do what they show',
    some(P, ['TheHelpOfTheCommandsSaysWhatTheyDoNow', 'TheUsageLinesOfAFrenchRunCarryNoEnglishProse', 'TheExamplesOfTheScaleOperationDoWhatTheyShow', 'TheStepAboutTheWholeSentenceNamesASpeciesSoThatThePlanListsTheTrees']))
row(9, 'QC12-14: English or raw text in a French run (parser reasons, the shape and numbers of a detail region, the origin, provider names, style presets, the CRS description, plural counts, the file named in an error)',
    some(P, ['EveryParserReasonOfAPlaceThatCannotBeReadIsFrenchInAFrenchRun', 'AFrenchRunNamesTheShapeAndWritesTheNumbersOfTheRegionsAndTheOriginInFrench', 'TheFrenchNamesOfTheProvidersWriteTheirResolutionWithTheDecimalComma', 'TheStylePresetsHaveFrenchNamesAndDescriptionsAndTheEnglishNameStillFindsThem', 'TheCrsDescriptionNamesItsFieldsInFrenchInAFrenchRun', 'TheFrenchCountsAgreeWithTheirNumber', 'TheAuditOfOneRasterFileAnswersInTheSingularInFrench', 'AFileThatCannotBeReadIsNamedInTheMessageAndAnErrorOfTheSettingsFileSaysWhichFile']))
row(10, 'QC12-17 and QC12-18: the low-site rule reads in the order of the code, the number of checks is the number of checks, the block window calls its way out Exit', some(P, ['TheLowSiteRuleReadsInTheOrderOfTheCodeAndTheNumberOfChecksIsTheNumberOfChecks', 'TheBlockWindowCallsItsWayOutExitInBothLanguagesAndTheStepSaysSo']))
row(11, 'QC12-20: MESSAGE_CODES.md has one uniform table of every code with its English and French text, generated from the string tables', some(D, ['TheTableOfEveryMessageCodeIsTheStringTableAndTheIntroPointsAtIt']))
row(12, 'QC12-22: the README, START_HERE and the manifest say the same about the licence (not chosen yet, may not be redistributed) and the LICENSE file is unchanged', some(D, ['TheReadmeAndTheStartGuideStateTheLicenceInTheSameWordsAndTheLicenceFileIsUnchanged']))
row(13, 'Fix round V records: the round document, the rows of this file, the differences against 1.0.0', some(D, ['TheRoundDocumentNamesEveryFindingAndTheTraceabilityRowsNameEveryTestOfTheRound', 'EveryHostTheGuidesNameInTheNetworkTableIsInTheStatement']))

doc = json.load(open('docs/traceability_expansion.json', encoding='utf-8'))
doc['rows'] = [r for r in doc['rows'] if not r['id'].startswith('FFIXV-')] + R
json.dump(doc, open('docs/traceability_expansion.json', 'w', encoding='utf-8', newline='\n'), indent=1, ensure_ascii=False)
open('docs/traceability_expansion.json', 'a', encoding='utf-8', newline='\n').write('\n')
used = {t for r in R for t in r['tests']}
allt = {full(c, n) for c, ns in tests.items() for n in ns}
print(len(R), 'rows;', len(allt), 'tests;', 'not named:', sorted(allt - used))
