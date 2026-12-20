namespace Terra.IO.Photos;

public interface IPhotoCrs
{
	string Id { get; }

	bool IsGeographic { get; }

	(double x, double y) ToLambert93(double x, double y);

	(double x, double y) FromLambert93(double x, double y);
}
