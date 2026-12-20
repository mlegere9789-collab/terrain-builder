namespace Terra.Style;

public sealed record RampConditionResult(string Condition, double MinDeltaE, double MeanDeltaE, int WorstPair, double WorstFromZ, double WorstToZ, string Verdict, bool LightnessMonotone, Rgb[] Simulated);
