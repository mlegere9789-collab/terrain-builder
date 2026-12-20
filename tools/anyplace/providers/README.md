# Provider tables

`providers_a.py` and `providers_b.py` are the source of `src/Terra.AnyPlace/Data/providers.json`:

    cd tools/anyplace/providers && python3 providers_b.py ../../../src/Terra.AnyPlace/Data/providers.json
    python3 ../update_provenance.py        # refresh the SHA-256 in PROVENANCE.md
    TERRA_UPDATE_DOCS=1 dotnet test tests/Terra.Tests.Unit --filter PlaceMatrixTests   # refresh docs/ANYPLACE_COVERAGE.md

Add a provider by adding one `P(...)` line. Fill `chk` (the `checked` field) only with what was actually called and when; an empty value means "taken from the provider's documentation, not called".
