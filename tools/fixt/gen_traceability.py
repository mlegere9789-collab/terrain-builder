#!/usr/bin/env python3
"""Writes the rows FFIXT-nn of docs/traceability_expansion.json (fix round T, QC-10): each finding area names the tests of tests/Terra.Tests.Unit/FixT that settle it.
Idempotent: rows whose id starts with FFIXT- are replaced. Run from the repository root:  python3 tools/fixt/gen_traceability.py"""
import json, re, glob, os

TESTDIR = 'tests/Terra.Tests.Unit/FixT'
tests = {}   # (class) -> [methods]
for f in sorted(glob.glob(TESTDIR + '/*.cs')):
    text = open(f, encoding='utf-8').read()
    cls = None
    pos = []
    for m in re.finditer(r'(?:public|internal)\s+(?:sealed\s+)?class\s+(\w+)', text):
        pos.append((m.start(), m.group(1)))
    for m in re.finditer(r'\[(Fact|Theory|RefPyFact)[^\]]*\]((?:\s*(?://[^\n]*)?\s*\[[^\]]*\])*)\s*(?://[^\n]*)?\s*public\s+(?:async\s+)?(?:Task|void)\s+(\w+)\s*\(', text):
        owner = [c for p, c in pos if p < m.start()][-1]
        tests.setdefault(owner, []).append(m.group(3))

def full(cls, name):
    return 'Terra.Tests.FixT.%s.%s' % (cls, name)

def pick(cls, pred=lambda n: True):
    return [full(cls, n) for n in tests.get(cls, []) if pred(n)]

R = []
def row(i, feature, names):
    R.append({'id': 'FFIXT-%02d' % i, 'module': 'FIX-T', 'feature': feature, 'tests': sorted(set(names))})

misc = 'FixTMiscTests'
row(1, 'QC10-03: a national height model is chosen only inside its own country (the coast tolerance is for coast segments of the outline, a land border is exact): fifteen border places, the shores, every land-border segment of every region pushed outwards, every catalogue grid at the border of every country, the country locator found without a project reference',
    pick('FixTHeightRegionTests', lambda n: n in ('TheLandOfANeighbourNextToFranceIsNeverServedByTheFrenchModel', 'PlacesInsideFranceAndItsShoresStillGetTheirNationalModel', 'TheCoastToleranceIsStillAboutFiveKilometresBeyondAShoreButNotTwentyKilometres', 'PointsJustOutsideEveryLandBorderOfEveryRegionNeverSelectIt', 'TheLandBorderFlagsAreMadeByTheGeneratorAndMatchTheOutlines', 'NoCatalogueGridOfOneCountryIsOfferedOnTheLandOfAnother', 'TheCountryLocatorOfTheAnyPlaceLibraryIsFoundWithoutAProjectReference')))
row(2, 'QC10-04 and QC10-15: a grid found by bare name never takes the French height system (the catalogue, its own metadata or "unknown vertical system", warning W1260), the names RAF20, RAC23 and EGM96 are never replaced by a file of a data folder, the SHA-256 of a found grid is recorded; terra height --grid says it too',
    pick('FixTHeightRegionTests', lambda n: n not in ('TheLandOfANeighbourNextToFranceIsNeverServedByTheFrenchModel', 'PlacesInsideFranceAndItsShoresStillGetTheirNationalModel', 'TheCoastToleranceIsStillAboutFiveKilometresBeyondAShoreButNotTwentyKilometres', 'PointsJustOutsideEveryLandBorderOfEveryRegionNeverSelectIt', 'TheLandBorderFlagsAreMadeByTheGeneratorAndMatchTheOutlines', 'NoCatalogueGridOfOneCountryIsOfferedOnTheLandOfAnother', 'TheCountryLocatorOfTheAnyPlaceLibraryIsFoundWithoutAProjectReference'))
    + [full(misc, 'AHeightConversionWithAGridOfUnknownSystemCarriesTheWarningW1260ButAKnownOneDoesNot'), full(misc, 'TerraHeightWithAGridOfUnknownSystemSaysSoInBothLanguagesAndNeverIgn69')])
row(3, 'QC10-05: one budget for what a compressed part of an input file may inflate to (64 times the file plus a flat allowance, at most 512 MB): hostile files of 0.5 MB for FBX, GeoTIFF, grid GeoTIFF, TIFF, PNG, 3MF, a zip of tiles, a package, a stored city and the point-block claim of LAZ and COPC allocate less than 200 MB',
    pick('FixTInflateTests'))
row(4, 'QC10-06: the live picture is converted to the bitmap of the platform by a tested pure function (red, green, blue order read from the platform, upside-down bitmaps, padded rows, four-byte pixels)',
    pick(misc, lambda n: n in ('ARgbBitmapGetsTheBytesInTheOrderOfThePicture', 'ABgrBitmapOfWindowsGetsBlueFirstSoTheSkyIsBlueAndNotOrange', 'ABitmapKeptUpsideDownByThePlatformGetsTheFirstRowLast', 'ARowThatIsLongerThanItsPixelsKeepsItsPaddingAndAFourByteBitmapGetsAnOpaqueFourthByte', 'TheOrderIsReadFromWhatThePlatformTranslatesForPureRedGreenBlueAndBlack', 'ProbesThatDoNotShowThreeDifferentBytesGiveNoOrderSoThePixelsAreSetOneByOne', 'FillRefusesAPictureOrADestinationThatIsTooSmall', 'TheWindowBuildsItsBitmapThroughTheTestedConversionAndNeverCopiesTheBytesBlindly')))
row(5, 'QC10-08 and QC10-09: the live window shares no changing state with its worker, ends no pass in silence, draws nothing after it closed; the scene is rebuilt in the background after the document was quiet for a time that grows with the cost of the last rebuild, and edits of another document are ignored',
    pick(misc, lambda n: n in ('TheWindowReadsNoStateOfTheSessionThatTheWorkerIsChanging', 'TheSceneIsRebuiltOnlyAfterTheDocumentHasBeenQuietForAWhileThatGrowsWithTheCostOfTheLastRebuild', 'TheHostFiltersTheDocumentEventsByItsDocumentAndRebuildsInTheBackground')))
row(6, 'QC10-10: a height grid download shows its progress, Esc cancels it, a timeout is not called a cancel (E1261), an unreadable answer is a message (E1263), two downloads of one grid do not share a part file, a cancelled or failed one leaves nothing; the messages W1260, E1261, E1263 in both languages',
    pick("FixTGridStoreTests") + pick(misc, lambda n: n in ('TheHttpFetchReportsHowManyBytesHaveArrivedAndTheCommandsWireEscAndTheTimeoutMessage', 'TheNewMessagesHaveTheirTextsInBothLanguagesWithTheirNumbers')))
row(7, 'QC10-18: hiding the current layer says which layer was not hidden and why, in both languages, and the Rhino host reports what Layers.Modify refused',
    pick(misc, lambda n: n in ('HidingTheCurrentLayerSaysWhichLayerWasNotHiddenAndWhyInBothLanguages', 'TheRhinoHostReportsTheLayersThatLayersModifyRefused')))
row(8, 'QC10-12: terra height and terra grids list speak French with French numbers, country and height-system names',
    pick(misc, lambda n: n in ('TheFrenchListOfHeightMethodsUsesFrenchNumbersCountriesAndNames', 'TheNamesOfTheHeightSystemsAreWrittenTheFrenchWay', 'TheHeightCommandTextsAreInTheStringTablesInBothLanguages')))
row(9, 'QC10-14: the thirty-five places of the world matrix (nine of them beside the border of the country of the shipped national model) are judged by NUMBERS against PROJ, not only by exit codes',
    pick('FixTWorldNumbersTests') + ['Terra.Tests.FixO.WorldMatrixTests.TheMatrixHoldsThirtyFivePlacesInTwentyEightCoordinateSystemsAndTwelveHeightSystems'])
row(10, 'QC10-01, QC10-02, QC10-07, QC10-11, QC10-16, QC10-17 and the corrected claims: the regeneration script of the differential list, one numbering rule for the owner steps, the threshold document, the SBOM scope, the release workflow with least privilege and pinned actions, the verification steps CO-93 to CO-95, the height document',
    pick('FixTDocsTests'))
d = json.load(open('docs/traceability_expansion.json', encoding='utf-8'))
d['rows'] = [r for r in d['rows'] if not r['id'].startswith('FFIXT-')] + R
open('docs/traceability_expansion.json', 'w', encoding='utf-8', newline='\n').write(json.dumps(d, indent=1, ensure_ascii=False))
n = sum(len(set(r['tests'])) for r in R)
print(len(R), 'rows', n, 'tests;', sum(len(v) for v in tests.values()), 'test methods found')
