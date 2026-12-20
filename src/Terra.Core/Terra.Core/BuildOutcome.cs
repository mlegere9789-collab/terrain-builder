using System.Collections.Generic;

namespace Terra.Core;

public sealed record BuildOutcome(bool VerificationRan, bool Verified, IReadOnlyList<CheckLine> Checks, long Faces, double AreaM2, double Seconds, string? ReportPath, bool Exact, double MaxError, int Warnings = 0, double WidthM = 0.0, double HeightM = 0.0, string Unit = "", double ModelPerMetre = 0.0, double FilledFraction = 0.0);
