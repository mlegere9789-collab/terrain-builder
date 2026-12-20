using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terra.Core;

public sealed class Job
{
	private static readonly JsonSerializerOptions Opts = new JsonSerializerOptions
	{
		WriteIndented = true,
		Converters = { (JsonConverter)new JsonStringEnumConverter() },
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
	};

	public int Schema { get; set; } = 1;


	public string Plugin { get; set; } = ProductVersion.Short;


	public string Rhino { get; set; } = "";


	public List<JobSource> Sources { get; set; } = new List<JobSource>();


	public ModelTransform Origin { get; set; } = new ModelTransform();


	public OriginChoice? OriginChoice { get; set; }

	public HeightOptions Height { get; set; } = new HeightOptions();


	public Aoi? Aoi { get; set; }

	/// <summary>
	/// Set by the pipeline (never by hand) once the coordinates of this job (the area, the origin, control points) were converted from the length unit of the data's coordinate system (feet ...) to metres,
	/// so that reading the job again does not convert them a second time. Absent (null) for the usual job in a metre coordinate system.
	/// </summary>
	public bool? CoordinatesInMetres { get; set; }

	/// <summary>The place and the data sources chosen for it (any place on Earth).</summary>
	public PlaceOptions Place { get; set; } = new PlaceOptions();

	public SurfaceOptions Surface { get; set; } = new SurfaceOptions();


	public SolidOptions Solid { get; set; } = new SolidOptions();


	public StyleOptions Style { get; set; } = new StyleOptions();


	public SunOptions Sun { get; set; } = new SunOptions();


	public EnvOptions Env { get; set; } = new EnvOptions();
	public RenderOptions Render { get; set; } = new RenderOptions();


	public VerifyOptions Verify { get; set; } = new VerifyOptions();


	public string OverlapRule { get; set; } = "Ask";


	public List<string> Acknowledged { get; set; } = new List<string>();


	public bool AcknowledgeAllWarnings { get; set; }

	public JobAuditOptions Audit { get; set; } = new JobAuditOptions();


	public bool SnapToNodes { get; set; } = true;


	public string ColorMode { get; set; } = "HypsoHillshade";


	public List<JobImage> Images { get; set; } = new List<JobImage>();


	public TextureOptions Texture { get; set; } = new TextureOptions();


	public double PrintScale { get; set; } = 1.0;


	public DocumentOptions Document { get; set; } = new DocumentOptions();


	public DerivedOptions Derived { get; set; } = new DerivedOptions();


	public ExtrasOptions Extras { get; set; } = new ExtrasOptions();


	public PointCloudOptions Points { get; set; } = new PointCloudOptions();


	public InputFormatOptions Input { get; set; } = new InputFormatOptions();


	public DataOpsOptions DataOps { get; set; } = new DataOpsOptions();


	public Dictionary<string, string>? ExpectedHashes { get; set; }

	public TinJobOptions Tin { get; set; } = new TinJobOptions();


	public LimitsOptions Limits { get; set; } = new LimitsOptions();


	public CityOptions City { get; set; } = new CityOptions();
	public FigureJobOptions Figures { get; set; } = new FigureJobOptions();


	public MaterialOptions Materials { get; set; } = new MaterialOptions();


	public IntentOptions Intent { get; set; } = new IntentOptions();


	public string ToJson()
	{
		return JsonSerializer.Serialize(this, Opts);
	}

	public static Job FromJson(string json)
	{
		int fromSchema;
		Job? obj = JsonSerializer.Deserialize<Job>(JobMigration.Migrate(json, out fromSchema), Opts) ?? throw new JsonException("empty job");
		JobNullRepair.Apply(obj);
		JobValidator.Check(obj);
		return obj;
	}

	/// <summary>
	/// Reads a job that came from a file or another program (a shared .terrajob, a request to the server). The online switches and endpoints it carries are
	/// reset: a file cannot turn the internet on. <paramref name="notice"/> says which were ignored (null when none).
	/// </summary>
	public static Job FromForeignJson(string json, out Msg? notice)
	{
		Job job = FromJson(json);
		notice = JobNetworkFlags.Notice(JobNetworkFlags.Strip(job));
		return job;
	}
}
