using System.Collections.Generic;

namespace Terra.Materials;

/// <summary>
/// Indices of refraction of the material classes of the built-in library (QC-8 finding M1: 72 of 82 rows had 1.0, which gives a normal-incidence reflectance
/// F0 of exactly 0, so no highlight and no grazing reflection on any wall, roof, floor or soil).
/// The renderer, the PBR pack and the glTF/USD writers all use <c>F0 = ((n - 1) / (n + 1))^2</c> for non-metals (about 0.04 for n = 1.5) and the Fresnel curve
/// that follows from n. Metals do not use n: with <c>Metallic</c> near 1 the specular colour is the base colour (the conductor path of <c>Bsdf</c>), and the
/// constant <see cref="ConductorCoat"/> only describes the clear coat that the non-metallic fraction of a partly metallic or painted surface would have.
/// Values are rounded textbook figures (Hecht, "Optics"; CRC Handbook of Chemistry and Physics, tables of refractive indices of minerals, polymers and
/// organic materials; Real-Time Rendering 4th ed., chapter 9, where most dielectrics have F0 between 0.02 and 0.05). They were not measured for this library:
/// real samples vary by a few hundredths, which changes F0 by less than 0.005.
/// </summary>
public static class MaterialIor
{
	/// <summary>Leaf cuticle and epicuticular wax of living plants: 1.4 to 1.5.</summary>
	public const double Vegetation = 1.45;

	/// <summary>Cellulose and lignin (wood, straw, reed, linen, cotton): 1.53 to 1.58, lower end for dry wood.</summary>
	public const double Cellulose = 1.53;

	/// <summary>Mineral soils and clays with organic matter: nominal 1.5 (quartz and clay minerals 1.5 to 1.56).</summary>
	public const double Soil = 1.5;

	/// <summary>Quartz (sand, sandstone, flint): 1.544 (ordinary ray) and 1.553 (extraordinary ray).</summary>
	public const double Quartz = 1.55;

	/// <summary>Feldspar-rich rock (granite, gneiss, basalt gravel): orthoclase 1.52, albite 1.53, plagioclase up to 1.57; granite with its quartz about 1.54.</summary>
	public const double Feldspar = 1.54;

	/// <summary>Calcite (limestone, marble): 1.658 and 1.486, polycrystalline mean about 1.6.</summary>
	public const double Calcite = 1.6;

	/// <summary>Water ice (snow grains and ice): 1.31.</summary>
	public const double Ice = 1.31;

	/// <summary>Fired clay (bricks, terracotta, roof tiles): nominal 1.5 (F0 = 0.04); the usual value for ceramics and other dielectrics that are not listed.</summary>
	public const double FiredClay = 1.5;

	/// <summary>Cement paste and concrete: nominal 1.5 (F0 = 0.04).</summary>
	public const double Cement = 1.5;

	/// <summary>Gypsum plaster: 1.52 to 1.53.</summary>
	public const double Gypsum = 1.52;

	/// <summary>Ceramic glaze (silicate glass with alumina): 1.5 to 1.6.</summary>
	public const double Glaze = 1.54;

	/// <summary>Slate (mica, chlorite and quartz): 1.55 to 1.6.</summary>
	public const double Slate = 1.57;

	/// <summary>Bitumen and asphalt binder: 1.5 to 1.6.</summary>
	public const double Bitumen = 1.55;

	/// <summary>Natural and EPDM rubber: 1.52.</summary>
	public const double Rubber = 1.52;

	/// <summary>Paint binders (acrylic 1.49, alkyd 1.50): the binder, not the pigment, makes the surface reflection.</summary>
	public const double Paint = 1.5;

	/// <summary>PVC 1.52 to 1.55, ABS 1.53.</summary>
	public const double Plastic = 1.54;

	/// <summary>Synthetic fibres (nylon 1.53, polypropylene 1.49).</summary>
	public const double Fibre = 1.52;

	/// <summary>Polyethylene (artificial turf blades): 1.51.</summary>
	public const double Polyethylene = 1.51;

	/// <summary>Corrosion products of iron (goethite 2.26 to 2.4; hematite is higher but absorbing): 2.3. Rust is only partly metallic in the library.</summary>
	public const double IronOxide = 2.3;

	/// <summary>Copper carbonates and sulphates of the green patina (malachite, brochantite): about 1.7.</summary>
	public const double CopperPatina = 1.7;

	/// <summary>Bare metals reflect through their base colour (conductor path); 1.5 is the inert value of the coat the non-metallic fraction would have.</summary>
	public const double ConductorCoat = 1.5;

	/// <summary>Normal-incidence reflectance of a dielectric of index n.</summary>
	public static double F0(double n)
	{
		double r = (n - 1.0) / (n + 1.0);
		return r * r;
	}

	/// <summary>
	/// The index the renderer and the exporters use for a library material: <paramref name="ior"/> when it is a real index (above 1.0), else 1.5. A value of 1.0
	/// is vacuum and would remove every reflection of an opaque surface; it only occurs in hand-made or imported materials.
	/// </summary>
	public static double Effective(double ior)
	{
		return ior > 1.0 + 1e-6 ? ior : 1.5;
	}

	/// <summary>Every class with its index, for the documentation and the tests.</summary>
	public static IReadOnlyList<KeyValuePair<string, double>> Classes { get; } = new[]
	{
		new KeyValuePair<string, double>("Vegetation", Vegetation), new KeyValuePair<string, double>("Cellulose", Cellulose), new KeyValuePair<string, double>("Soil", Soil),
		new KeyValuePair<string, double>("Quartz", Quartz), new KeyValuePair<string, double>("Feldspar", Feldspar), new KeyValuePair<string, double>("Calcite", Calcite),
		new KeyValuePair<string, double>("Ice", Ice), new KeyValuePair<string, double>("FiredClay", FiredClay), new KeyValuePair<string, double>("Cement", Cement),
		new KeyValuePair<string, double>("Gypsum", Gypsum), new KeyValuePair<string, double>("Glaze", Glaze), new KeyValuePair<string, double>("Slate", Slate),
		new KeyValuePair<string, double>("Bitumen", Bitumen), new KeyValuePair<string, double>("Rubber", Rubber), new KeyValuePair<string, double>("Paint", Paint),
		new KeyValuePair<string, double>("Plastic", Plastic), new KeyValuePair<string, double>("Fibre", Fibre), new KeyValuePair<string, double>("Polyethylene", Polyethylene),
		new KeyValuePair<string, double>("IronOxide", IronOxide), new KeyValuePair<string, double>("CopperPatina", CopperPatina), new KeyValuePair<string, double>("ConductorCoat", ConductorCoat)
	};
}
