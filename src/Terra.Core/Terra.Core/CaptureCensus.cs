using System.Globalization;

namespace Terra.Core;

public sealed record CaptureCensus(string AcquisitionFrom, string AcquisitionTo, string Missions, string Editions, string Sensors, long Points, int Tiles)
{
	public string Describe()
	{
		return "acquired " + AcquisitionFrom + " to " + AcquisitionTo + ((Missions.Length > 0) ? ("; mission " + Missions) : "") + ((Editions.Length > 0) ? ("; edition " + Editions) : "") + ((Points > 0) ? ("; " + Points.ToString("N0", CultureInfo.InvariantCulture) + " points in the sidecars") : "") + ((Sensors.Length > 0) ? ("; sensors " + Sensors) : "");
	}
}
