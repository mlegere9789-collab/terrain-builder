using System.Collections.Generic;

namespace Terra.Core;

/// <summary>Sex used by the anthropometry tables; Neutral averages both tables.</summary>
public enum FigureSex
{
	Neutral,
	Female,
	Male
}

/// <summary>The 31 things a person figure can be doing.</summary>
public enum FigureActivity
{
	Stand,
	StandRelaxed,
	ArmsCrossed,
	HandsInPockets,
	Wave,
	Point,
	Talk,
	PhoneCall,
	PhoneText,
	Photograph,
	Walk,
	CarryBag,
	Run,
	Jog,
	KickBall,
	ThrowBall,
	CatchBall,
	Jump,
	Dance,
	Stretch,
	YogaTree,
	SitChair,
	SitBench,
	SitGround,
	ReadSitting,
	ReadStanding,
	TypeLaptop,
	Crouch,
	Kneel,
	TieShoe,
	LieBack
}

public enum FigureHairStyle
{
	Bald,
	Buzz,
	Short,
	Medium,
	Long,
	Bun,
	Ponytail,
	Curly
}

public enum FigureTop
{
	None,
	TShirt,
	LongSleeve,
	Tank,
	Jacket,
	Dress
}

public enum FigureBottom
{
	None,
	Trousers,
	Shorts,
	Skirt
}

public enum FigureShoes
{
	Barefoot,
	Shoes,
	Boots,
	Sandals
}

public enum FigureHat
{
	None,
	Cap,
	Beanie,
	WideHat
}

public enum FigureDetail
{
	Low,
	Medium,
	High
}

public enum FigureKind
{
	Person,
	Animal,
	Crowd
}

public enum AnimalSpecies
{
	Dog,
	Cat,
	Horse,
	Cow,
	Sheep,
	Deer,
	Rabbit,
	Pigeon,
	Sparrow,
	Crow,
	Duck,
	Gull
}

public enum AnimalPose
{
	Stand,
	Walk,
	Trot,
	Run,
	Sit,
	Lie,
	Sleep,
	Graze,
	Sniff,
	Peck,
	Fly,
	Float
}

public enum CrowdProfile
{
	Mixed,
	Young,
	Mature,
	Ageing,
	Children,
	YoungAdults
}

public enum CrowdArrangement
{
	Scattered,
	Flow,
	Gathering,
	Queue
}

/// <summary>Defaults of the person that TerrainFigure offers first (every value is a setting, searchable by name).</summary>
public sealed class FigurePersonOptions
{
	public double Age { get; set; } = 35.0;

	public FigureSex Sex { get; set; } = FigureSex.Neutral;

	/// <summary>Standing height in centimetres; 0 means "take it from the percentile for this age and sex".</summary>
	public double HeightCm { get; set; }

	public double HeightPercentile { get; set; } = 50.0;

	public double BuildPercentile { get; set; } = 50.0;

	/// <summary>Scales the reference height table for populations that are on average shorter (below 1) or taller (above 1).</summary>
	public double PopulationScale { get; set; } = 1.0;

	/// <summary>0 = very light skin, 1 = very dark skin (Fitzpatrick I to VI spread over the range).</summary>
	public double SkinShade { get; set; } = 0.35;

	public string HairColour { get; set; } = "DarkBrown";

	public bool AutoGrey { get; set; } = true;

	public double HairGrey { get; set; }

	public FigureHairStyle HairStyle { get; set; } = FigureHairStyle.Short;

	public string EyeColour { get; set; } = "Brown";

	public FigureTop Top { get; set; } = FigureTop.TShirt;

	public string TopColour { get; set; } = "Blue";

	public FigureBottom Bottom { get; set; } = FigureBottom.Trousers;

	public string BottomColour { get; set; } = "Navy";

	public FigureShoes Shoes { get; set; } = FigureShoes.Shoes;

	public string ShoeColour { get; set; } = "Brown";

	public FigureHat Hat { get; set; } = FigureHat.None;

	public string HatColour { get; set; } = "Grey";

	public bool Backpack { get; set; }

	public bool Glasses { get; set; }

	/// <summary>0 = upright, 1 = strongly slouched; added to the stoop that comes with age.</summary>
	public double Posture { get; set; } = 0.1;

	public FigureActivity Activity { get; set; } = FigureActivity.Stand;

	/// <summary>Moment within the movement, 0 to 1 (a stride, a kick, a wave).</summary>
	public double Phase { get; set; } = 0.25;

	/// <summary>Effort or amplitude of the activity, 0 (gentle) to 1 (vigorous).</summary>
	public double Intensity { get; set; } = 0.5;

	/// <summary>Direction the figure faces, in degrees clockwise from the model's +Y axis ("north").</summary>
	public double FacingDeg { get; set; }
}

public sealed class FigureAnimalOptions
{
	public AnimalSpecies Species { get; set; } = AnimalSpecies.Dog;

	public AnimalPose Pose { get; set; } = AnimalPose.Stand;

	/// <summary>Size relative to a typical adult of the species (0.5 to 1.6).</summary>
	public double SizeScale { get; set; } = 1.0;

	/// <summary>0 = newborn proportions, 1 = adult.</summary>
	public double Maturity { get; set; } = 1.0;

	public string CoatColour { get; set; } = "Brown";

	public string SecondaryColour { get; set; } = "Cream";

	public double Phase { get; set; } = 0.25;

	public double FacingDeg { get; set; }
}

public sealed class FigureCrowdOptions
{
	/// <summary>Exact number of people; 0 means "use the density".</summary>
	public int Count { get; set; }

	public double DensityPerSquareMetre { get; set; } = 0.08;

	public CrowdProfile Profile { get; set; } = CrowdProfile.Mixed;

	public CrowdArrangement Arrangement { get; set; } = CrowdArrangement.Scattered;

	public double FlowDeg { get; set; }

	/// <summary>Share of people who are standing or walking together in pairs, trios and families.</summary>
	public double GroupShare { get; set; } = 0.4;

	/// <summary>Number of different people modelled once and repeated (keeps the file small).</summary>
	public int Variants { get; set; } = 24;

	public double MinSpacing { get; set; } = 0.5;

	/// <summary>Skin shades drawn for the crowd (0 = lightest, 1 = darkest); narrow the range to show the people of one place.</summary>
	public double SkinShadeMin { get; set; }

	public double SkinShadeMax { get; set; } = 1.0;

	public long Seed { get; set; } = 1;
}

/// <summary>All settings of the figures module (people, animals, crowds).</summary>
public sealed class FigureJobOptions
{
	public FigureKind Kind { get; set; }

	public FigureDetail Detail { get; set; } = FigureDetail.Medium;

	public bool UseTexture { get; set; }

	public bool SnapToGround { get; set; } = true;

	public bool ReuseBlocks { get; set; } = true;

	public string LayerName { get; set; } = "Terrain Builder::Figures";

	public FigurePersonOptions Person { get; set; } = new FigurePersonOptions();

	public FigureAnimalOptions Animal { get; set; } = new FigureAnimalOptions();

	public FigureCrowdOptions Crowd { get; set; } = new FigureCrowdOptions();
}
