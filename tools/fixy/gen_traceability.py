#!/usr/bin/env python3
"""Writes the rows FFIXY-nn of docs/traceability_expansion.json (fix round Y: the owner's review of the Where? box, the examples that left the product, the panel, version 1.0.2).
Idempotent: rows whose id starts with FFIXY- are replaced; the script fails when a test of tests/Terra.Tests.Unit/FixY is named by no row. Run from the repository root:  python3 tools/fixy/gen_traceability.py"""
import json, re, glob

TESTDIR = 'tests/Terra.Tests.Unit/FixY'
tests = {}
for f in sorted(glob.glob(TESTDIR + '/*.cs')):
    text = open(f, encoding='utf-8').read()
    pos = [(m.start(), m.group(1)) for m in re.finditer(r'(?:public|internal)\s+(?:sealed\s+)?(?:static\s+)?class\s+(\w+)', text)]
    for m in re.finditer(r'public\s+(?:async\s+)?(?:Task|void)\s+(\w+)\s*\(', text):
        before = text[:m.start()]
        seg = before[before.rfind('\n\t}') + 1:] if '\n\t}' in before else before
        if '[Fact' not in seg and '[Theory' not in seg:
            continue
        owner = [c for p, c in pos if p < m.start()][-1]
        tests.setdefault(owner, []).append(m.group(1))


def full(cls, name):
    return 'Terra.Tests.FixY.%s.%s' % (cls, name)


def allof(cls):
    return [full(cls, n) for n in tests.get(cls, [])]


def some(cls, names):
    missing = [n for n in names if n not in tests.get(cls, [])]
    assert not missing, (cls, missing)
    return [full(cls, n) for n in names]


R = []


def row(i, feature, names):
    R.append({'id': 'FFIXY-%02d' % i, 'module': 'FIX-Y', 'feature': feature, 'tests': sorted(set(names))})


P, O, S, T = 'FixYPlaceTests', 'FixYPostalTests', 'FixYShipTests', 'FixYTutorialTests'
row(1, 'Where? box: what an English-speaking person types resolves (boston, ma / Boston MA / Boston, Massachusetts / austin tx / portland, or against portland, me / toronto, on / sydney nsw / perth, wa / london, uk / cambridge, ma against cambridge, uk), in any case and spacing, with US states and DC, Canadian provinces, Australian states and UK nations by name and by code; a name that repeats across states (Springfield, Columbus, Richmond, Arlington, Washington, Rochester, Aurora, Lancaster, Franklin, Salem) is told apart by the state in every way of typing it',
    some(P, ['WhatAnEnglishSpeakerTypesFindsTheCity', 'TheStateDecides', 'WithAStateAProvinceANationOrACountryThePlaceIsExact_AndNothingElseIsSaid', 'ACityNameThatRepeatsAcrossStatesIsToldApartByTheStateInEveryWayOfTypingIt', 'EveryUsStateIsReachedByItsCodeAndByItsNameInAnyCase', 'EveryCanadianProvinceAustralianStateAndUkNationIsReached', 'TheRegionsAreTheFiftyStatesDcTheTerritoriesTheProvincesTheAustralianStatesAndTheUkNations', 'EveryRegionCodeOfTheListIsAKnownRegionOfItsCountry', 'CoordinatesAndOtherFormsAreNotAffected']))
row(2, 'Where? box: a bare name with one match resolves at once; a bare name that several places share is a short list (at most eight, the most populous first, one click), never a pick by size, also with the online search on (nothing is sent); a code that is a state and a country asks when both have the city',
    some(P, ['ABareNameThatSeveralPlacesShareIsAShortListAndNeverAPick', 'ABareNameThatHasOnePlaceResolvesAtOnceAndNothingElseIsSaid', 'ABareNameWithSeveralPlacesIsNeverResolvedBySizeNotEvenWhenOneIsAGreatCity', 'NoPathPicksAPlaceBySizeWithoutSayingSo', 'ANameThatSeveralPlacesShareIsAListEvenWithTheOnlineSearchOn_NothingIsSentAndNothingIsPicked', 'ACodeThatIsBothAStateAndACountryAsksWhenBothHaveTheCity'])
    + some(O, ['NoCodePathPicksAPlaceBySizeWithoutTellingTheUser']))
row(3, 'Where? box: the offline list holds the named places of every country whatever their size (about 5.3 million: villages, hamlets, neighbourhoods, local areas, counties, regions, countries; Overture Maps with OpenStreetMap contributors ODbL, GeoNames CC BY 4.0, USGS GNIS public domain), compact, in shards read one at a time; every place is found again by what it is typed as',
    some(P, ['TheListHoldsTheLargeCitiesOfTheEnglishSpeakingCountriesAndTheCapitalsOfTheWorld', 'TheListIsOneCompressedFileOfShards_AndNoShardIsLarge', 'EveryPlaceOfTheListIsFoundAgainByWhatItIsTypedAs']) + allof('FixYPlacesTests'))
row(4, 'Where? box: the failure is one short line that says what to try and, with the online search off, that ticking it lets the program ask the place service (only the name is sent); with it on the line does not ask again',
    some(P, ['WhatTheBoxCannotFindIsOneShortHelpfulLine', 'WithTheOnlineSearchOffTheLineSaysHowToTurnItOn_AndNothingIsSent', 'WithTheOnlineSearchOnAndNothingFoundTheLineDoesNotAskForTheBoxAgain', 'TheStatusLineAlwaysNamesThePlaceWithItsStateOrCountryAndTheMapZone'])
    + some(S, ['ThePlaceBoxAnswersInTwoShortLinesAtMost_TheStatusAndTheCountOfDataListed']))
row(5, 'Postal codes of 122 countries offline (GeoNames, CC BY 4.0): every country with data resolves a code typed with its country name, the shape of a code tells the country (UK, Canada, Netherlands, Ireland, Japan, Poland, Portugal, Brazil, Latvia, Luxembourg), the positions equal the means of the raw GeoNames rows',
    some(O, ['ACodeTypedWithItsCountryNameResolvesToTheRowsOfGeoNames', 'ACodeWhoseShapeTellsTheCountryNeedsNoCountryWord', 'TheExamplesOfTheOwner', 'ACodeTheTableDoesNotKnowIsOneShortLine']))
row(6, 'Postal codes: a number several countries use is listed with the countries it fits and never resolved for the person; typed with the country (02139 US, us 02139, 02139, USA, Cambridge, MA 02139) it is exact; every way of writing a US ZIP and ZIP+4',
    some(O, ['ANumberSeveralCountriesUseIsListedWithTheCountriesItFits_NeverResolvedForThePerson', 'EveryWayOfWritingAUsZipCode']))
row(7, 'Postal codes: the status line names the place, the postal code, the country and the map zone; the countries bundled and their precision are in docs/POSTAL_COVERAGE.md; the table stays a small bundled file',
    some(O, ['TheStatusLineNamesThePlaceThePostalCodeTheCountryAndTheMapZone', 'TheBundledCountriesAreTheOnesTheCoverageDocumentLists', 'TheTableIsASmallBundledFile']))
row(8, 'The E-1027 villa, its tile, its attribution, the real French COPC sample and the folder real-lidar-france leave what the product ships and shows (guides, manuals, release notes, wizard, panel, strings, README, terra sample, package script); the tile stays as test data under tests/data',
    some(S, ['NothingThatShipsOrIsShownNamesTheVillaItsTileTheRealSampleOrTheirNumbers', 'TheProductCodeNamesNoRealExample', 'TheE1027TileIsTestDataOnlyAndNothingOfThePackageCopiesIt', 'ThePackagedTutorialFolderHoldsOnlyTheSyntheticTilesAndTheirNote', 'TheSamplesHoldNoRealDataAndNoFolderOfAnyCountry']))
row(9, 'The face counts that the guides state for the tutorial are those of the synthetic examples (read by running them); the self-test reads a synthetic tile',
    some(S, ['TheGuidesStateTheFaceCountsThatTheSyntheticTutorialsReallyGive', 'TheSelfTestReadsASyntheticTile']) + allof(T))
row(10, 'The IGN service is one provider among the others: no default, no first-run mention, its imagery setting among the advanced ones, its download button only inside metropolitan France',
    some(S, ['TheIgnServiceIsOneProviderAmongTheOthers_NoDefault_NoFirstRunMention_NoCommonSetting']))
row(11, 'The panel has its blocks in order (Where, Current terrain, Actions, What do you want to do, More tools, Quick settings), a thin line above each, short texts',
    some(S, ['ThePanelHasItsBlocksInOrder_WithOneHeadingEach_AndNoLongText']))

doc = json.load(open('docs/traceability_expansion.json', encoding='utf-8'))
doc['rows'] = [r for r in doc['rows'] if not r['id'].startswith('FFIXY-')] + R
open('docs/traceability_expansion.json', 'w', encoding='utf-8', newline='\n').write(json.dumps(doc, indent=1, ensure_ascii=False) + '\n')
used = {t for r in R for t in r['tests']}
allt = {full(c, n) for c, ns in tests.items() for n in ns}
print(len(R), 'rows;', len(allt), 'tests;', 'not named:', sorted(allt - used))
