#!/usr/bin/env python3
"""Writes the FM3-xx rows (module M3 Env) into the top-level `rows` array of docs/traceability_expansion.json. Idempotent: earlier FM3 rows are replaced, nothing else is touched.
Every test named here must exist in tests/Terra.Tests.Unit/Env (the script stops if one does not; EnvDocsTests checks it again by reflection)."""
import json, os, re, sys
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
P = os.path.join(root, 'docs', 'traceability_expansion.json')
T = os.path.join(root, 'tests', 'Terra.Tests.Unit', 'Env')
NS = 'Terra.Tests.Env.'

ROWS = [
 ('Place of the site from the Earth anchor, a Terrain Builder model, typed coordinates (any notation, via the place module) or a place name; typed elevation wins; invalid places refused with E1053',
  'EnvPlaceTests', ['IsValid_AcceptsEveryPlaceOnEarthAndNothingElse', 'Resolve_ManualUsesTheTypedCoordinates', 'Resolve_ManualRefusesInvalidCoordinatesWithE1053', 'Resolve_AutoUsesTheEarthAnchorAndItsElevation', 'Resolve_AModelStampGivesThePlaceFromItsCoordinateSystem', 'Resolve_AModelStampSouthOfTheEquatorGivesSouthernLatitude', 'Resolve_ABrokenStampFallsThroughToTheError', 'Resolve_ByNameTakesCoordinatesInAnyUsualNotation_ThroughThePlaceModule', 'Resolve_ByNameFindsKnownPlacesOfTheBuiltInListWithoutTheNetwork', 'Resolve_ByNameNotInTheListNeedsTheOnlineSearch', 'Resolve_ATypedElevationWinsOverTheAnchorsAndTheModels']),
 ('Coordinates are rounded before they are sent (0 to 4 decimals, no negative zero); file-name-safe slug of any place name',
  'EnvPlaceTests', ['Rounded_ReducesWhatIsSent_AndNeverShowsNegativeZero', 'Rounded_KeepsTheNameAndRoundsTheElevationToMetres', 'PrecisionKm_FollowsTheDecimals', 'Describe_UsesHemisphereLettersAndNoCountry', 'Slug_IsAlwaysASafeFileName', 'Slug_IsCutAtFortyCharacters']),
 ('Message codes 1050 to 1059: exactly ten, English and French with the same placeholders, translated topic names, no other module uses them, no country in the texts',
  'EnvMessagesTests', ['TheModuleOwnsExactlyTheCodes1050To1059', 'SeverityFollowsTheLetter', 'NoOtherModuleUsesTheseCodes', 'EveryCodeHasEnglishAndFrenchWithTheSamePlaceholders', 'TheFactoriesFillEveryPlaceholder', 'FormatGivesTheFrenchTextWithoutTouchingTheGlobalLanguage', 'FormatEqualsTheGlobalLocalisationForBothLanguages', 'TheTopicNamesOfTheOfflineAndStaleMessagesAreTranslated', 'MessagesNameNoCountryAndNoDefaultPlace']),
 ('Provider registry: every service has licence, credit, terms, host, interval and size limit; addresses are owned by exact host and path over https only; other modules can register providers',
  'EnvProvidersTests', ['TheBuiltInProvidersHaveEverythingTheConsentTextAndTheCreditsNeed', 'ProviderIdsAreUniqueAndEveryTopicHasOne', 'NothingInTheRegistryNamesACountry', 'Owner_FindsTheProviderOfARegisteredAddress', 'Owner_RefusesEverythingElse', 'Owner_RefusesNullAndRelativeAddresses', 'Register_AddsAProviderOfAnotherModuleAndUnregisterRemovesIt', 'Register_RefusesBadRecords', 'Register_RefusesNull']),
 ('The statement about network use and the credits are generated from the provider registry (hosts, licences, terms, what is sent, how coarse), in English and French',
  'EnvProvidersTests', ['TheConsentTextNamesEveryServiceItWouldContact_GeneratedFromTheRegistry', 'TheConsentTextMentionsOnlyTheHostsOfTheChosenTopics', 'WithNoTopicTheTextSaysNothingNeedsTheInternet', 'TheConsentTextStatesHowCoarseTheSentCoordinatesAre', 'ThePlaceSearchIsSaidToSendTheTypedNameNotCoordinates', 'TheUseNotesOfTheProvidersAreShown', 'CreditsComeFromTheProvidersThatWereUsedOnly_SortedAndWithoutDuplicates']),
 ('Consent gate: no permission means no network (default off), offline mode wins over consent, the transport is never reached, the message names service and host',
  'EnvClientTests', ['TheGateDecidesFromConsentOfflineModeAndTheSavedCopy', 'WithoutConsentTheTransportIsNeverReached_EvenForEveryProvider', 'InOfflineModeTheTransportIsNeverReached_EvenWithConsent', 'TheNoConsentMessageNamesTheServiceAndItsHost_AndTheOfflineMessageNamesTheTopic', 'ACancelledRequestSendsNothing']),
 ('Consent gate: only registered https addresses go out; redirects are not followed; the client name is generic; the log lists what was sent',
  'EnvClientTests', ['AnAddressThatNoProviderOwnsIsRefusedBeforeAnythingIsSent', 'AVeryLongAddressIsRefused', 'ARedirectIsNotFollowed', 'TheClientNameIsGenericAndCarriesNothingOfThePerson', 'TheLogRecordsWhatWasSentAndWhatWasNot']),
 ('Saved copies in the gate: fresh for the hours of the provider, refresh, copies reused offline and across sessions, old copies used with warning W1056, failures with E1054 or the old copy',
  'EnvClientTests', ['ACopyIsFreshForTheHoursOfTheProvider', 'TheCallerCanChooseHowLongACopyIsFresh', 'ACopyFromTheFutureIsNotTrusted', 'RefreshAsksAgainEvenWhenTheCopyIsFresh_ButOnlyWithConsent', 'AnAnswerIsSavedWithItsDate_AndTheSecondAskIsAnsweredFromTheCopy', 'ACopyServesAnotherClientAndAnotherSession', 'ANetworkFailureWithoutACopyIsE1054', 'ANetworkFailureWithAnOldCopyGivesTheCopyAndAWarning_NeverAnError', 'AClientErrorIsNotRetriedAndCarriesTheReasonOfTheService', 'TooManyRequestsAndServerErrorsAreRetriedOnceAfterAPause', 'AServerThatKeepsFailingGivesUpAfterTheRetries', 'AnEmptyAnswerIsAFailure']),
 ('Answers are read before they are saved: an unreadable answer is not cached, an unreadable copy is deleted, the old readable copy is the fallback; politeness: spacing per host, soil service 12 s',
  'EnvClientTests', ['AnAnswerThatCannotBeReadIsNotSaved', 'ACopyThatCannotBeReadIsDeletedAndTheServiceIsAsked', 'WhenTheNewAnswerCannotBeReadTheOldReadableCopyIsUsed', 'AcceptIsCalledOnTheBodyThatIsReturned', 'TwoRequestsToTheSameHostAreSpacedByTheProvidersInterval', 'RequestsToOtherHostsAreNotDelayed_AndTheSoilServiceHasItsLongerInterval', 'ReasonReadsTheErrorBodiesOfTheServices', 'TheLimitedStreamStopsAnAnswerThatGrowsPastTheLimit']),
 ('Offline mode: the default of every setting keeps the network closed; permission and offline mode ordering',
  'EnvProvidersTests', ['TheDefaultSettingsNeverAllowTheNetwork', 'OfflineModeBeatsConsent']),
 ('On-disk cache (the saved answers that TerrainEnvCache shows, opens and clears): atomic write, sorted-parameter SHA-256 keys, corrupt or foreign files ignored, oldest-first pruning, clear, list, default folder in the user profile',
  'EnvCacheTests', ['PutThenGetGivesTheSameEntry', 'TheOrderOfTheParametersDoesNotChangeTheKey', 'ADifferentRequestIsAMiss', 'ACorruptFileIsIgnoredAndRemoved', 'AFileThatBelongsToAnotherRequestIsRefused', 'AnEntryOfAnotherFormatOrWithBadFieldsIsAMiss', 'PutReplacesAndLeavesNoTemporaryFile', 'PruneRemovesTheOldestFirstUntilTheLimitFits', 'ClearRemovesEverythingAndTheEmptyFolders', 'ListGivesTheEntriesOldestFirst', 'AFolderThatDoesNotExistYetIsEmptyNotAnError', 'TheDefaultFolderIsInTheUserProfileNotInTheDocument', 'TheStampIsTheInvariantUtcForm', 'Remove_DeletesOneEntry']),
 ('Service addresses: coordinates, units, forecast days, history window stable all year, elevation for downscaling, soil properties and depths, earthquake radius and no end date; culture independent; every address owned by the registry',
  'EnvApisTests', ['TheForecastAddressHasTheCoordinatesTheUnitsAndTheTimeZoneSetting', 'TheForecastDaysAreLimitedToWhatTheServiceAllows', 'AGivenElevationIsPassedSoThatTheValuesFitThatHeight', 'CoordinatesAreWrittenWithThePointAndNoNegativeZero', 'TheAddressesDoNotDependOnTheCultureOfTheComputer', 'TheHistoryIsWholeYearsEndingWithTheLastCompleteOne', 'TheHistoryAddressIsTheSameAllYearSoOneSavedCopyServesAllYear', 'TheHistoryAsksForTheSevenSeriesTheAnalysisNeeds', 'TheElevationAddressIsShort', 'TheSoilAddressAsksForTheEightPropertiesAndThreeDepthsAsTheMean', 'TheEarthquakeAddressLimitsTheRadiusAndHasNoEndDate', 'EveryAddressBelongsToAProviderOfTheRegistry']),
 ('Readers of the documented answer shapes (forecast, archive, elevation, soil with d_factor scaling, earthquakes): values, nulls as NaN, bad answers refused with E1052',
  'EnvApisTests', ['TheForecastIsRead', 'AMissingValueOfTheForecastIsNaN_NotZero', 'ABadForecastIsE1052', 'TheReasonOfAServiceErrorIsInTheMessage', 'TheArchiveIsReadWithEverySeries', 'NullsInTheArchiveBecomeNaN', 'AnArchiveTooShortForAClimateIsRefused', 'ABadArchiveIsE1052', 'TheElevationIsRead', 'ABadElevationIsE1052', 'TheSoilIsReadAndTheServiceScalingFactorIsApplied', 'TheSoilMeanIsWeightedByThicknessOfTheLayers', 'ASoilMapWithNoValuesIsEmpty', 'ABadSoilAnswerIsE1052', 'TheEarthquakesAreRead_AndNonEarthquakesLeftOut', 'AnEmptyCatalogueIsNotAnError', 'ABadCatalogueIsE1052', 'EventsWithMissingFieldsAreSkipped']),
 ('Real transport code through an in-process HTTP handler: status and body, size limit, time-out, cancel, redirects not followed, https only, generic headers',
  'EnvTransportTests', ['ItReadsStatusAndBody_WithAccentsIntact', 'ItSendsTheGivenGenericClientNameAndJsonAcceptHeaderAndNothingElse', 'AnErrorStatusIsNotAnException_TheClientDecides', 'ARedirectIsReportedNotFollowed', 'TheRealClientIsBuiltWithoutAutomaticRedirects', 'AnAnswerLargerThanTheLimitIsRefusedWhileItIsRead_AndAnAnswerWithinItIsKept', 'AnAnswerWithNoLengthIsLimitedToo', 'AnAnswerThatNeverComesTimesOutWithAClearSentence', 'ACancelledRequestEndsAsCancelled_NotAsATimeout', 'AFailedConnectionIsATransportFailureWithTheReasonOfTheSystem', 'TheSharedHttpLayerRefusesAnAddressThatIsNotHttps', 'ThroughTheGateTheRealTransportFlowsFromRegistryToCacheToReport', 'ADefaultTransportNeverTouchesTheNetworkUntilTheGateAllowsIt']),
 ('Climate normals for any place: 15 labelled places on all continents, both hemispheres and both sides of the antimeridian; monthly curves, annual rain, wind rose, hardiness zone, Koppen class built into each fixture',
  'EnvClimateTests', ['TheKoppenClassIsTheOneTheFixtureWasBuiltFor', 'TheMonthlyMeanTemperatureFollowsTheAnalyticCurve', 'TheAnnualRainIsTheFixturesAnnualRain', 'TheWarmestMonthIsInSummerOfTheHemisphereOfThePlace', 'TheWindRoseSumsToOneAndPointsWhereTheFixtureBlowsFrom', 'TheHardinessZoneMatchesTheYearlyMinimum', 'EveryDerivedNumberIsFiniteAndSensible', 'TheSeasonsFlipInTheSouthernHemisphere']),
 ('Climate figures checked by brute force on the daily series: degree days (any base), frost, hot, growing and heavy-rain days, extremes with dates, solar energy; gaps, short and empty series',
  'EnvClimateTests', ['DegreeDaysAndCountsEqualABruteForceOnTheDailySeries', 'TheBaseTemperatureMovesHeatingAndCoolingAgainstEachOther', 'TheExtremesCarryTheirDates', 'SolarEnergyIsMegajoulesConvertedToKilowattHours', 'AMonthWithTooFewDaysIsLeftOut_AndWithItTheClimateZone', 'ScatteredGapsUnderTenPercentStillCount', 'AYearWithTooManyGapsIsNotCountedInTheYearlyFigures', 'AnEmptySeriesGivesAnEmptyResult', 'ASingleYearWorks']),
 ('USDA hardiness zones at every band boundary, monotonic; wind sectors of sixteen',
  'EnvClimateTests', ['TheHardinessZonesAreTheUsdaBandsOfFiveDegreesFahrenheit', 'TheHardinessBoundariesAreMonotonic', 'TheSectorOfADirectionIsOfSixteen', 'TheSectorNamesAreSixteenAndStartAtNorth']),
 ('Soil: every point of the USDA texture triangle has exactly one of twelve classes, centres of the classes, soil reaction classes, carbon, drainage and hydrologic group, summary of fixtures, empty and inconsistent soils',
  'EnvSoilTests', ['EveryPointOfTheTextureTriangleHasExactlyOneOfTheTwelveClasses', 'TheClassIsTheOneOfTheUsdaTriangleAtItsCentre', 'TheSizesAreScaledToAddToOneHundred', 'MissingOrImpossibleSizesGiveNoClass', 'TheAcidityClassesAreThoseOfTheUsdaSoilReactionTable', 'TheOrganicCarbonClasses', 'EveryTextureHasADrainageClassAndAHydrologicGroup', 'DrainageGetsSlowerAsTheSoilGetsFiner', 'TheSummaryOfAFixtureGivesBackWhatWasPutInIt', 'ASoilMapThatIsEmptyHereGivesAnEmptySummary', 'SizesThatDoNotAddUpAreFlagged']),
 ('Hazards: great-circle distance incl. across the antimeridian, earthquake summary and levels at every threshold, heat, cold, rain, wind, drought and low-site levels, not-assessed when data is missing',
  'EnvHazardsTests', ['TheDistanceIsTheGreatCircleOnTheMeanEarth', 'TheDistanceCrossesTheAntimeridianTheShortWay', 'TheSummaryKeepsOnlyEventsInsideTheRadiusAndAboveTheMagnitude', 'ThePickOfTheStrongestAndTheNearestIsDeterministicOnTies', 'NoEventsMeansNoMaximum', 'TheSeismicLevelFollowsCountAndMagnitude', 'TheHeatLevel', 'TheColdLevel', 'TheRainLevel', 'TheWindLevel', 'TheDroughtLevel', 'ALowSiteIsWorthCheckingButNeverMoreThanModerate', 'WithNoDataEveryHazardIsListedAsNotAssessed_ExceptTheOnesTheElevationAnswers', 'WithClimateAndQuakesEverythingIsAssessedAndCarriesItsFigures', 'ADesertIsDryAndAColdSiteHasFrost']),
 ('Time zone of any place: order of trust (settings, weather service, search, document, nearest place, longitude), offset and saving time by hemisphere, warnings near borders and at sea; right zone for every place of the matrix',
  'EnvSiteTests', ['TheNearestPlaceGivesTheRightZoneForEveryPlaceOfTheMatrix', 'TheSettingsBeatTheServiceTheSearchTheDocumentAndTheNearestPlace', 'TheOrderOfTrustIsSettingsServiceSearchDocumentNearest', 'AFixedOffsetCanBeNamed', 'TheOffsetAndTheSavingTimeFollowTheSeasonOfTheHemisphere', 'OffsetTextHasSignAndMinutes', 'OpenSeaFarFromAnyKnownPlaceGetsTheLongitudeZoneAndAWarning', 'ANamedZoneNeverWarns', 'NearAZoneBorderTheNearestPlaceIsNotTrusted']),
 ('Sun context offline: day length through the year, solstices, polar day and night, the antimeridian and the poles',
  'EnvSiteTests', ['AtTheEquatorEveryDayIsAboutTwelveHours', 'BernHasAboutSixteenHoursAtMidsummerAndEightAtMidwinter', 'InTheSouthTheLongestDayIsInDecember', 'InsideTheArcticCircleThereIsPolarDayAndPolarNight', 'TodayInTheArcticWinterIsPolarNight', 'TodayInTheAntarcticSummerIsPolarDay', 'AnOrdinaryDayHasSunriseBeforeSunsetAsClockTimes', 'TheSunWorksAtTheAntimeridianAndAtThePoles', 'EveryPlaceOfTheMatrixHasADayLengthBetweenZeroAndTwentyFour']),
 ('Whole run for every place of the matrix against the fixture network: complete report, zone from the weather service online and from the nearest place offline',
  'EnvServiceTests', ['EveryPlaceOfTheMatrixGivesACompleteReport', 'TheZoneOfTheWeatherServiceIsUsedWhenOnline_TheNearestPlaceWhenOffline', 'TheStepsAreReportedInOrderAndEndWithDone', 'ACancelledRunStopsBeforeTheNextRequest', 'TheSettingsChooseWhichPartsAreAskedFor', 'NothingAskedForMeansNoNetworkAndNoFailure']),
 ('Offline mode with a clear message: no permission and no copy sends nothing and the report says why; offline with permission sends nothing; an online report can be remade offline with identical bytes; old copies with a warning',
  'EnvServiceTests', ['WithoutConsentAndWithoutSavedCopiesNothingGoesOnTheNetworkAndTheReportSaysWhy', 'OfflineModeWithConsentStillSendsNothing_AndSaysE1051', 'AfterOneOnlineRunTheSameReportWorksOfflineWithTheSameBytes', 'OldSavedCopiesAreUsedWithAWarningWhenTheServicesCannotBeReached', 'RefreshAsksTheServicesAgain', 'TheSavedCopiesAreTrimmedToTheSizeLimit']),
 ('Partial failure: one failing or unreadable service leaves the other parts complete; privacy: only rounded coordinates and nothing of the person or the file is sent; the network section lists the addresses',
  'EnvServiceTests', ['WhenOneServiceFailsTheOtherPartsAreStillComplete', 'ABadAnswerOfOneServiceIsE1052AndTheOthersStillWork', 'AGivenElevationIsUsedAndNotAskedFor_AndItReachesTheWeatherRequests', 'OnlyTheRoundedCoordinatesAreEverSent', 'NothingAboutThePersonOrTheFileEverAppearsInARequest', 'TheNetworkSectionListsExactlyTheAddressesThatWereSent']),
 ('Place by name through the place module: known places need no network, unknown names go through the same gate and are saved for offline, refused with E1050 without permission; anchor and document name',
  'EnvServiceTests', ['ANameOfTheBuiltInListNeedsNoNetwork', 'AnUnknownNameIsLookedUpOnlineThroughTheSameGate_AndSavedForOffline', 'AnUnknownNameWithoutConsentIsRefusedWithAClearMessageAndNothingIsSent', 'ANoPlaceAtAllIsE1053', 'TheEarthAnchorOfTheDocumentIsTheDefaultPlace', 'TheNameOfTheDocumentNamesTheSiteWhenThePlaceHasNoName', 'TheClientIsTheRealOneWhenNoTransportIsGiven_ButNeverUsedWithoutConsent']),
 ('Report files: names by place, formats, folder created, no files without a folder',
  'EnvServiceTests', ['TheFilesAreWrittenUnderTheNameOfThePlace', 'TheFormatChoosesTheFiles', 'NoOutputFolderMeansNoFiles']),
 ('Report in English and French for every place: complete sections, no placeholders, no NaN; well-formed self-contained HTML with working anchors; escaping',
  'EnvReportTests', ['TheEnglishReportOfEveryPlaceIsComplete', 'TheFrenchReportOfEveryPlaceIsCompleteAndFrench', 'TheHtmlOfEveryPlaceIsWellFormedAndSelfContained', 'TheFrenchHtmlDeclaresFrench', 'TheTextOfTheHtmlEscapesWhatItMust', 'TablesOfWordsAreLeftAlignedInTextAndHtml_TablesOfNumbersAreNot']),
 ('Reports are deterministic and independent of the interface language and the computer culture; decimal comma in French, point in English; units imperial or metric',
  'EnvReportTests', ['TheSameDataGivesTheSameBytesEveryTime', 'TheReportDoesNotDependOnTheInterfaceLanguageOrTheComputerCulture', 'TheFrenchReportUsesTheDecimalCommaAndTheEnglishOneThePoint', 'ImperialUnitsAreConvertedInTheReportButNotInTheData', 'FahrenheitIsExact', 'InchesAreExact', 'SpeedsAndLengthsConvert', 'TheFormatterNeverPrintsNegativeZero']),
 ('Credits and licences come from the provenance of the providers whose data is in the report; use notes; no credit for parts not loaded',
  'EnvReportTests', ['TheCreditsComeFromTheProvidersWhoseDataIsInTheReport', 'APartThatWasNotLoadedHasNoCredit', 'TheCreditsAreTheSameInBothLanguagesBecauseTheyAreTheProvidersOwnWords', 'TheLicencesAndUseNotesOfTheServicesAreInTheSourcesSection']),
 ('Report content: desert, polar, southern and equatorial sites, sun times, forecast and monthly tables, hazards with the disclaimer, honest not-assessed text',
  'EnvReportTests', ['ADesertSiteReportsDryMonthsAndHighDroughtButTheDisclaimerAlwaysAppears', 'ThePolarSiteSaysPolarDayAndPolarNightInBothLanguages', 'TheSouthernHemisphereSiteHasItsSeasonsTheRightWayRound', 'ThePlaceSourceIsStatedAndNoCountryIsAssumed', 'TheRealDayLengthsAndSunTimesAppear', 'TheForecastTableHasOneRowPerDay', 'TheMonthlyTableHasTwelveMonthsAndAYearColumn', 'TheHazardTableListsSevenHazardsWithTheirBasis', 'WithoutDataTheHazardsAreNotAssessedAndTheReportSaysWhy']),
 ('SVG charts (climate diagram, wind rose): valid, labelled, right number of marks, language only in words',
  'EnvReportTests', ['TheChartsAreValidSvgWithTheRightNumberOfMarks', 'TheRainBarsAreTallerWhereItRainsMore', 'TheAxisStepIsOneTwoOrFiveTimesAPowerOfTen', 'TheChartsAreIdenticalInTheTwoLanguagesExceptForTheirWords']),
 ('JSON, CSV and files: documented keys, invariant numbers, 13 CSV lines, UTF-8 without byte order mark, render equals write',
  'EnvReportTests', ['TheJsonHasTheDocumentedKeysAndInvariantNumbers', 'TheCsvHasAHeaderTwelveMonthsAndDotDecimals', 'TheCsvWithoutClimateStillHasTheDaylight', 'TheFilesAreUtf8WithoutAByteOrderMark', 'RenderGivesTheSameContentAsWrite']),
 ('Window model of TerrainReport: three pages, Back and Exit, place checks, consent text and plan line, topics, fields per place mode, advanced settings complement, zone choices',
  'EnvUiAndDocSummaryTests', ['TheWindowHasThreePagesAndBackIsOffOnTheFirst', 'BackGoesBackOnePageAtATimeAndKeepsTheSettings', 'ExitAsksOnlyWhenSomethingWasChangedAndNothingWasMade', 'AnImpossiblePlaceStopsTheFirstPageWithTheMessage', 'ANameNotInTheListNeedsConsentOrCoordinates_AndSaysWhichInTheRightWords', 'TheAnchorOfTheDocumentIsTheDefaultPlace', 'WithNoPlaceTheLiveLineIsTheMessage', 'ANameThatNeedsASearchIsSaidToBeLookedUpLater', 'TheTopicsFollowTheSettings', 'ThePlanLineSaysWhatWillHappen', 'WithNothingToAskThePlanSaysSoWhateverTheConsent', 'TheConsentTextOfTheWindowIsTheGeneratedStatement', 'ThePlaceFieldsFollowThePlaceMode', 'EveryOptionIsOnAPageOrInTheSearchableAdvancedPanel_NeverBoth_NeverNeither', 'TheZoneListStartsWithTheZoneOfThePlaceAndHasNoDuplicates', 'TheDefaultsOfTheWindowKeepTheNetworkClosed']),
 ('Summary kept in the Rhino file (round trip, unknown formats ignored, shared keys) and the model note in both languages',
  'EnvUiAndDocSummaryTests', ['TheSummaryRoundTrips', 'TheSummaryCarriesTheMonthlyNormalsThatTheTreesAndLawnsToolTakesAsMeasuredNormals', 'ASummaryWithoutAClimateOrWithAnIncompleteOneGivesNoMonthlyClimate', 'TheSummaryOfASiteWithNoClimateHasNullsNotZeros', 'ASummaryThisVersionDoesNotUnderstandIsIgnored', 'TheKeysAreTheOnesOtherToolsRead', 'TheNoteHasThePlaceTheZoneAndTheClimateInBothLanguages']),
 ('Settings: every Env option is a job option with a catalog entry (English and French label and tip, keywords), a range, a documented default, survives the job file; presets never carry the permission or a place',
  'EnvSettingsAndLocalisationTests', ['EveryOptionIsAJobOptionUnderEnv', 'EveryOptionHasACatalogEntryWithEnglishAndFrenchLabelAndTip', 'EveryNumericOptionHasARangeThatTheDefaultIsInside', 'TheDefaultsAreTheDocumentedOnes', 'TheDefaultsNameNoCountryAndNoPlace', 'TheEnvSettingsSurviveTheJobFile', 'ASharedPresetNeverCarriesThePermissionOrAPlaceOrAFolderOfTheUser', 'ThePreferencesThatAreNotPersonalCanBeShared', 'TheWizardNamesTheGroupInBothLanguages']),
 ('Localisation: every string key used by the code exists in English and French with equal placeholders; French is French',
  'EnvSettingsAndLocalisationTests', ['EveryLiteralStringKeyUsedInTheCodeExistsInBothLanguages', 'TheStringKeysBuiltFromPartsAllExist', 'EveryEnvStringHasTheSamePlaceholdersInBothLanguages', 'FrenchStringsAreReallyFrenchWhereTheyShouldBe', 'TheStringGeneratorsAreTheSourceOfTheCatalog_AndAreIdempotent']),
 ('Guards: comment swallow, option labels, AcceptNothing, no English prompts, one unit table, background work, stamps, net48 APIs, invariant culture, injected clock',
  'EnvGuardTests', ['TheModuleHasTheFilesTheGuardsLookAt', 'CommentSwallow_NoStatementHidesBehindADoubleSlash', 'OptionLabel_OptionNamesAreLettersAndDigitsAndLabelsAreLocalised', 'AcceptNothing_EveryPromptThatOffersEnterAcceptsIt', 'NoEnglishLiteralInAPromptOrAMessageLine', 'ModelUnitScale_UnitsComeFromTheOneTable', 'BackgroundWork_TheLoadingRunsInsideTheWorkerAndProgressIsNotCreatedThere', 'StampKeys_ObjectsAreAddedOnlyThroughTheStampedHelpers', 'Net48_TheLibraryUsesOnlyApisThatExistOnNetFramework', 'InvariantCulture_NumbersAreFormattedAndParsedWithoutTheComputerCulture', 'TheLibraryReadsTheClockOnlyWhereItIsInjected']),
 ('Guards of the consent gate: every network call of the module goes through the one gate in the right order, the registry is the only place that names a host, no country is named, window layout, command identity, CLI',
  'EnvGuardTests', ['EveryNetworkCallGoesThroughTheOneGate', 'TheTransportIsCalledOnlyByTheClientAndTheDefaultTransportIsCreatedOnlyByTheRunner', 'TheRegistryIsTheOnlyPlaceThatNamesAHost', 'NothingInTheModuleNamesACountry', 'UiLayout_DialogScrollsHasBackAndExitAndFitsASmallScreenAtLargeText', 'PluginAssemblyIdentity_CommandsAreRegisteredByEnglishName', 'TheTerrainReportCommandStillOpensTheBuildReportThroughTheSameCode', 'TheCliHasTheEnvCommandAndTheReportAlias']),
 ('Documents: manual chapter and commands in both languages, verification steps, message codes, provenance, notices, ENV.md and release notes',
  'EnvDocsTests', None),
]

def methods(cls):
    for fn in os.listdir(T):
        if not fn.endswith('.cs'): continue
        s = open(os.path.join(T, fn), encoding='utf-8').read()
        if re.search(r'class\s+' + cls + r'\b', s):
            return set(re.findall(r'\[(?:Fact|Theory)\][^\n]*\n(?:\s*\[[^\n]*\]\n)*\s*public (?:void|async Task)\s+(\w+)\(', s))
    raise SystemExit('class not found: ' + cls)

def main():
    d = json.load(open(P, encoding='utf-8'))
    rows = [r for r in d['rows'] if not r['id'].startswith('FM3-')]
    n = 0
    docs = None
    for feature, cls, names in ROWS:
        have = methods(cls)
        if names is None:
            names = sorted(have)
        for m in names:
            if m not in have:
                raise SystemExit('test not found: %s.%s' % (cls, m))
        n += 1
        rows.append({'id': 'FM3-%02d' % n, 'module': 'M3 Env', 'feature': feature, 'tests': [NS + cls + '.' + m for m in names]})
    # every test of the module is named by a row: the ones the list above does not name go to the last row of their class
    named = {}
    for r in rows:
        if r['id'].startswith('FM3-'):
            for t in r['tests']:
                named.setdefault(t.rsplit('.', 1)[0], set()).add(t.rsplit('.', 1)[1])
    for cls in sorted({c for _, c, _ in ROWS}):
        missing = sorted(methods(cls) - named.get(NS + cls, set()))
        if missing:
            last = [r for r in rows if r['id'].startswith('FM3-') and any(t.startswith(NS + cls + '.') for t in r['tests'])][-1]
            last['tests'].extend(NS + cls + '.' + m for m in missing)
    d['rows'] = rows
    json.dump(d, open(P, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    open(P, 'a').write('\n')
    print('FM3 rows:', n)

main()
