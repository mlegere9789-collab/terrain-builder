using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Materials;

/// <summary>
/// The built-in material library: physically based materials drawn procedurally, so they are CC0 by construction,
/// need no download and work offline anywhere on Earth. Names and search words are in English and French.
/// </summary>
public static class MaterialLibrary
{
	private static readonly Lazy<IReadOnlyList<PbrMaterial>> Table = new Lazy<IReadOnlyList<PbrMaterial>>(Build);

	public static IReadOnlyList<PbrMaterial> All
	{
		get
		{
			return Table.Value;
		}
	}

	public static PbrMaterial Find(string id)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			return null;
		}
		string t = id.Trim().ToLowerInvariant();
		return All.FirstOrDefault(m => m.Id == t);
	}

	public static PbrMaterial Get(string id)
	{
		PbrMaterial m = Find(id);
		if (m == null)
		{
			throw new KeyNotFoundException("No material with the id '" + id + "'.");
		}
		return m;
	}

	public static IEnumerable<PbrMaterial> InCategory(MaterialCategory c)
	{
		return All.Where(m => m.Category == c);
	}

	/// <summary>The material a surface of this kind gets when the user does not choose one (selected wall -> brick).</summary>
	public static PbrMaterial DefaultFor(SurfaceUse use)
	{
		switch (use)
		{
		case SurfaceUse.Wall:
			return Get("brick-red");
		case SurfaceUse.Roof:
			return Get("roof-clay-tiles");
		case SurfaceUse.Water:
			return Get("water-calm");
		case SurfaceUse.Glass:
			return Get("glass-clear");
		case SurfaceUse.Floor:
			return Get("concrete-paving");
		default:
			return Get("grass-lawn");
		}
	}

	private static PatternSpec P(PatternKind kind, int cols, int rows, double gap = 0.0, double stagger = 0.0, double aspect = 1.0, int freq = 6, int octaves = 5, double contrast = 0.5, double detail = 0.5, double jitter = 1.0, double dome = 0.5, double aux = 0.0, double aux2 = 0.0, bool vertical = false)
	{
		return new PatternSpec { Kind = kind, Cols = cols, Rows = rows, Gap = gap, Stagger = stagger, Aspect = aspect, Freq = freq, Octaves = octaves, Contrast = contrast, Detail = detail, Jitter = jitter, Dome = dome, Aux = aux, Aux2 = aux2, Vertical = vertical };
	}

	private static PbrMaterial Mk(string id, MaterialCategory cat, string en, string fr, SurfaceUse uses, PatternSpec pat, string col, string col2, string gap, double cvar, double tvar, double rough, double rvar, double metal, double transp, double ior, double relief, double tw, double th, string kwEn, string kwFr)
	{
		return new PbrMaterial
		{
			Id = id,
			Category = cat,
			NameEn = en,
			NameFr = fr,
			Uses = uses,
			Pattern = pat,
			Color = Rgb.Hex(col),
			Color2 = Rgb.Hex(col2 ?? col),
			GapColor = Rgb.Hex(gap ?? col),
			ColorVariation = cvar,
			ToneVariation = tvar,
			Roughness = rough,
			RoughnessVariation = rvar,
			Metallic = metal,
			Transparency = transp,
			Ior = ior,
			Relief = relief,
			TileWidthM = tw,
			TileHeightM = th,
			KeywordsEn = Split(kwEn),
			KeywordsFr = Split(kwFr)
		};
	}

	private static string[] Split(string s)
	{
		return s.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
	}

	private const SurfaceUse W = SurfaceUse.Wall;
	private const SurfaceUse G = SurfaceUse.Ground;
	private const SurfaceUse R = SurfaceUse.Roof;
	private const SurfaceUse F = SurfaceUse.Floor;

	private static IReadOnlyList<PbrMaterial> Build()
	{
		MaterialCategory gr = MaterialCategory.Ground;
		MaterialCategory wa = MaterialCategory.Water;
		MaterialCategory ma = MaterialCategory.Masonry;
		MaterialCategory ro = MaterialCategory.Roof;
		MaterialCategory wo = MaterialCategory.Wood;
		MaterialCategory me = MaterialCategory.Metal;
		MaterialCategory gl = MaterialCategory.Glass;
		MaterialCategory pa = MaterialCategory.Paving;
		MaterialCategory fi = MaterialCategory.Finish;
		List<PbrMaterial> l = new List<PbrMaterial>();

		// ---- ground and nature
		l.Add(Mk("grass-lawn", gr, "Lawn grass", "Pelouse", G | F, P(PatternKind.Grass, 96, 24, freq: 6, contrast: 0.5, detail: 0.7), "#4E7F2B", "#6C9A38", null, 0.5, 0.35, 0.92, 0.1, 0, 0, MaterialIor.Vegetation, 0.8, 1.0, 1.0, "grass,lawn,turf,green,garden,yard", "herbe,gazon,pelouse,vert,jardin"));
		l.Add(Mk("grass-meadow", gr, "Meadow grass", "Prairie", G, P(PatternKind.Grass, 64, 16, freq: 5, contrast: 0.9, detail: 0.9), "#5F8A33", "#A8A653", null, 0.7, 0.45, 0.95, 0.1, 0, 0, MaterialIor.Vegetation, 1.0, 1.5, 1.5, "meadow,field,wild grass,pasture,prairie", "prairie,pré,champ,herbe haute,pâturage"));
		l.Add(Mk("grass-dry", gr, "Dry grass", "Herbe sèche", G, P(PatternKind.Grass, 80, 20, freq: 6, contrast: 0.7, detail: 0.8), "#B4A260", "#8F7F45", null, 0.6, 0.4, 0.95, 0.1, 0, 0, MaterialIor.Cellulose, 0.9, 1.0, 1.0, "dry grass,straw,savanna,hay,yellow grass,dead grass", "herbe sèche,paille,savane,foin,herbe jaune"));
		l.Add(Mk("soil-dark", gr, "Dark soil", "Terre sombre", G, P(PatternKind.Blotch, 1, 1, freq: 8, octaves: 6, contrast: 0.7, detail: 0.9), "#4A3626", "#33261B", null, 0.5, 0.45, 0.97, 0.1, 0, 0, MaterialIor.Soil, 1.2, 1.5, 1.5, "soil,dirt,earth,ground,garden soil,dark earth,humus", "terre,sol,terre de jardin,humus,terre noire"));
		l.Add(Mk("soil-clay", gr, "Clay soil", "Argile", G, P(PatternKind.Blotch, 1, 1, freq: 5, octaves: 6, contrast: 0.6, detail: 0.7), "#A66F47", "#8A5A38", null, 0.5, 0.4, 0.9, 0.1, 0, 0, MaterialIor.Soil, 1.0, 1.5, 1.5, "clay,red earth,terracotta soil,laterite,orange soil", "argile,terre rouge,latérite,terre cuite"));
		l.Add(Mk("mud", gr, "Mud", "Boue", G, P(PatternKind.Blotch, 1, 1, freq: 4, octaves: 5, contrast: 0.8, detail: 0.5), "#5B452F", "#3F2F20", null, 0.4, 0.4, 0.35, 0.3, 0, 0, MaterialIor.Soil, 1.4, 1.5, 1.5, "mud,wet earth,mire,swamp,bog", "boue,terre mouillée,bourbier,marais"));
		l.Add(Mk("sand-beach", gr, "Beach sand", "Sable de plage", G, P(PatternKind.Speckle, 256, 1, freq: 4, contrast: 0.3, detail: 1.0, aux2: 0.0), "#DCC89A", "#C8B07E", null, 0.3, 0.25, 0.95, 0.05, 0, 0, MaterialIor.Quartz, 0.5, 2.0, 2.0, "sand,beach,dune,sandy,shore", "sable,plage,dune,sableux,rivage"));
		l.Add(Mk("sand-desert", gr, "Desert sand", "Sable du désert", G, P(PatternKind.Speckle, 256, 1, freq: 3, contrast: 0.6, detail: 0.9), "#C99A5B", "#B2824A", null, 0.4, 0.3, 0.95, 0.05, 0, 0, MaterialIor.Quartz, 0.6, 3.0, 3.0, "desert,sand,red sand,orange sand,dune,sahara", "désert,sable rouge,sable orange,dune,sahara"));
		l.Add(Mk("gravel", gr, "Gravel", "Gravier", G | F, P(PatternKind.Stones, 40, 40, gap: 0.05, jitter: 1.0, dome: 1.0, freq: 40, detail: 0.9), "#9A9488", "#6F6A60", "#4A463F", 0.9, 0.3, 0.9, 0.1, 0, 0, MaterialIor.Feldspar, 1.5, 1.0, 1.0, "gravel,stones,crushed stone,path,driveway,chippings", "gravier,cailloux,pierre concassée,allée,graviers"));
		l.Add(Mk("pebbles", gr, "Pebbles", "Galets", G, P(PatternKind.Stones, 18, 18, gap: 0.1, jitter: 0.9, dome: 1.0, freq: 30, detail: 0.7), "#B0A794", "#7D7667", "#3F3B33", 1.0, 0.25, 0.55, 0.2, 0, 0, MaterialIor.Quartz, 1.8, 1.0, 1.0, "pebbles,river stones,cobbles,round stones,shingle", "galets,cailloux ronds,pierres de rivière"));
		l.Add(Mk("snow", gr, "Snow", "Neige", G | R, P(PatternKind.Blotch, 1, 1, freq: 5, octaves: 5, contrast: 0.25, detail: 0.6), "#F2F5F8", "#DCE4EE", null, 0.4, 0.12, 0.7, 0.1, 0, 0, MaterialIor.Ice, 0.5, 2.0, 2.0, "snow,white,winter,snowy", "neige,blanc,hiver,enneigé"));
		l.Add(Mk("forest-floor", gr, "Forest floor", "Sous-bois", G, P(PatternKind.Stones, 22, 22, gap: 0.0, jitter: 1.0, dome: 0.4, freq: 20, detail: 0.9), "#5E4A2D", "#8A6A35", null, 1.0, 0.45, 0.97, 0.1, 0, 0, MaterialIor.Soil, 1.0, 1.5, 1.5, "forest,woodland,leaf litter,leaves,undergrowth,humus", "forêt,sous-bois,feuilles mortes,litière,bois"));
		l.Add(Mk("rock-granite", gr, "Granite rock", "Roche granitique", G | W, P(PatternKind.Blotch, 1, 1, freq: 7, octaves: 6, contrast: 1.0, detail: 1.0), "#8C8C8A", "#5E5E5D", null, 0.6, 0.55, 0.88, 0.15, 0, 0, MaterialIor.Feldspar, 1.8, 2.0, 2.0, "granite,rock,boulder,cliff,grey rock,mountain", "granit,roche,rocher,falaise,roche grise,montagne"));
		l.Add(Mk("rock-limestone", gr, "Limestone rock", "Roche calcaire", G | W, P(PatternKind.Stones, 4, 6, gap: 0.45, jitter: 0.7, dome: 0.1, freq: 12, detail: 1.0), "#CFC7B2", "#A99F86", "#6E6757", 0.8, 0.35, 0.9, 0.15, 0, 0, MaterialIor.Calcite, 1.7, 3.0, 3.0, "limestone,chalk,cliff,pale rock,white rock", "calcaire,craie,falaise,roche claire"));
		l.Add(Mk("moss", gr, "Moss", "Mousse", G | W, P(PatternKind.Blotch, 1, 1, freq: 10, octaves: 6, contrast: 0.9, detail: 1.0), "#3F6B2A", "#6E9442", null, 0.6, 0.5, 0.98, 0.05, 0, 0, MaterialIor.Vegetation, 1.0, 0.8, 0.8, "moss,lichen,green,mossy,algae", "mousse,lichen,vert,moussu,algues"));
		l.Add(Mk("ice", gr, "Ice", "Glace", G | W, P(PatternKind.Speckle, 128, 1, freq: 3, contrast: 0.3, detail: 0.4, aux: 0.7), "#CFE6F2", "#A9CFE3", "#FFFFFF", 0.5, 0.2, 0.12, 0.1, 0, 0.35, 1.31, 0.4, 3.0, 3.0, "ice,frozen,glacier,frost,rink", "glace,gelé,glacier,givre,patinoire"));

		// ---- water
		l.Add(Mk("water-calm", wa, "Calm water", "Eau calme", SurfaceUse.Water, P(PatternKind.Waves, 1, 1, freq: 1, aux: 0.15, detail: 0.5), "#3F6F85", "#2E5568", null, 0.2, 0.15, 0.04, 0.02, 0, 0.55, 1.33, 0.25, 6.0, 6.0, "water,lake,pond,calm,still,river,reservoir", "eau,lac,étang,calme,rivière,bassin"));
		l.Add(Mk("water-ripple", wa, "Rippled water", "Eau ridée", SurfaceUse.Water, P(PatternKind.Waves, 1, 1, freq: 2, aux: 0.6, detail: 0.7), "#3A6A80", "#2A5163", null, 0.3, 0.2, 0.06, 0.03, 0, 0.5, 1.33, 0.6, 5.0, 5.0, "ripples,waves,rippled,river,stream,breeze", "rides,vagues,ridée,rivière,ruisseau,brise"));
		l.Add(Mk("water-sea", wa, "Sea water", "Eau de mer", SurfaceUse.Water, P(PatternKind.Waves, 1, 1, freq: 3, aux: 1.0, detail: 0.9), "#1F5A6E", "#14424F", null, 0.35, 0.25, 0.08, 0.04, 0, 0.45, 1.34, 0.9, 20.0, 20.0, "sea,ocean,waves,salt water,marine,coast", "mer,océan,vagues,eau salée,marin,côte"));
		l.Add(Mk("water-pool", wa, "Pool water", "Eau de piscine", SurfaceUse.Water, P(PatternKind.Waves, 1, 1, freq: 2, aux: 0.25, detail: 0.2), "#38C0C9", "#2AA7B4", null, 0.2, 0.1, 0.03, 0.01, 0, 0.6, 1.33, 0.3, 3.0, 3.0, "pool,swimming pool,turquoise,aqua,fountain", "piscine,turquoise,bassin,fontaine"));

		// ---- masonry
		l.Add(Mk("brick-red", ma, "Red brick", "Brique rouge", W, P(PatternKind.Bricks, 8, 16, gap: 0.13, stagger: 0.5, aspect: 3.0, freq: 24, detail: 0.9), "#A8442F", "#7E3524", "#B7AF9F", 0.55, 0.3, 0.88, 0.12, 0, 0, MaterialIor.FiredClay, 1.0, 1.8, 1.2, "brick,red brick,brickwork,wall,masonry,terracotta,facade", "brique,brique rouge,briquetage,mur,maçonnerie,façade"));
		l.Add(Mk("brick-yellow", ma, "Yellow brick", "Brique jaune", W, P(PatternKind.Bricks, 8, 16, gap: 0.13, stagger: 0.5, aspect: 3.0, freq: 24, detail: 0.9), "#C9A55F", "#A8854A", "#BDB6A5", 0.5, 0.28, 0.88, 0.12, 0, 0, MaterialIor.FiredClay, 1.0, 1.8, 1.2, "yellow brick,london brick,buff brick,cream brick,brickwork", "brique jaune,brique crème,briquetage"));
		l.Add(Mk("brick-brown", ma, "Dark brown brick", "Brique brun foncé", W, P(PatternKind.Bricks, 8, 16, gap: 0.13, stagger: 0.5, aspect: 3.0, freq: 24, detail: 0.9), "#6F4535", "#4F2F25", "#8E877A", 0.55, 0.3, 0.86, 0.12, 0, 0, MaterialIor.FiredClay, 1.0, 1.8, 1.2, "dark brick,brown brick,engineering brick,brickwork", "brique brune,brique foncée,briquetage"));
		l.Add(Mk("brick-white", ma, "White painted brick", "Brique peinte en blanc", W, P(PatternKind.Bricks, 8, 16, gap: 0.12, stagger: 0.5, aspect: 3.0, freq: 24, detail: 0.7), "#E4DED2", "#D2CBBD", "#CFC8BA", 0.4, 0.2, 0.85, 0.1, 0, 0, MaterialIor.Paint, 0.9, 1.8, 1.2, "white brick,painted brick,whitewashed,brickwork", "brique blanche,brique peinte,blanchi à la chaux"));
		l.Add(Mk("brick-grey", ma, "Grey brick", "Brique grise", W, P(PatternKind.Bricks, 8, 16, gap: 0.13, stagger: 0.5, aspect: 3.0, freq: 24, detail: 0.8), "#7A7F84", "#5F666B", "#A09E97", 0.5, 0.25, 0.85, 0.12, 0, 0, MaterialIor.FiredClay, 0.9, 1.8, 1.2, "grey brick,gray brick,blue brick,brickwork", "brique grise,brique bleue,briquetage"));
		l.Add(Mk("concrete-smooth", ma, "Smooth concrete", "Béton lisse", W | F | R, P(PatternKind.Blotch, 1, 1, freq: 6, octaves: 6, contrast: 0.4, detail: 0.7), "#A9A9A5", "#8E8E8A", null, 0.4, 0.25, 0.8, 0.15, 0, 0, MaterialIor.Cement, 0.35, 2.0, 2.0, "concrete,cement,grey,smooth,beton", "béton,ciment,gris,lisse"));
		l.Add(Mk("concrete-rough", ma, "Rough concrete", "Béton brut de décoffrage", W | F, P(PatternKind.Speckle, 192, 1, freq: 5, contrast: 0.6, detail: 1.0, aux: 0.0, aux2: 0.25), "#9A9893", "#7D7B76", null, 0.5, 0.35, 0.92, 0.12, 0, 0, MaterialIor.Cement, 1.4, 2.0, 2.0, "rough concrete,raw concrete,exposed concrete,shuttered,brutalist,grey wall", "béton brut,décoffrage,brutaliste,mur gris"));
		l.Add(Mk("concrete-block", ma, "Concrete blocks", "Parpaings", W, P(PatternKind.Bricks, 4, 8, gap: 0.05, stagger: 0.5, aspect: 2.0, freq: 16, detail: 0.9), "#A6A39B", "#8F8C85", "#8A877F", 0.5, 0.3, 0.9, 0.1, 0, 0, MaterialIor.Cement, 1.1, 1.6, 1.6, "concrete block,cinder block,breeze block,cmu,block wall", "parpaing,bloc béton,agglo,mur en parpaings"));
		l.Add(Mk("stone-ashlar", ma, "Ashlar stone", "Pierre de taille", W, P(PatternKind.Bricks, 4, 8, gap: 0.03, stagger: 0.5, aspect: 2.0, freq: 16, detail: 0.8), "#CFC3A8", "#B9AB8E", "#8F8573", 0.6, 0.3, 0.9, 0.12, 0, 0, MaterialIor.Calcite, 1.0, 2.4, 2.4, "ashlar,stone wall,cut stone,limestone blocks,facade stone,masonry", "pierre de taille,mur en pierre,calcaire,appareil"));
		l.Add(Mk("stone-rubble", ma, "Rubble stone wall", "Mur en moellons", W, P(PatternKind.Stones, 7, 5, gap: 0.4, jitter: 0.95, dome: 0.25, freq: 14, detail: 1.0), "#9C9382", "#6F675A", "#4C463D", 0.9, 0.35, 0.93, 0.12, 0, 0, MaterialIor.Feldspar, 1.9, 2.0, 1.4, "rubble,stone wall,dry stone,fieldstone,rustic,old wall,moellon", "moellons,mur de pierre,pierre sèche,rustique,vieux mur"));
		l.Add(Mk("stone-sandstone", ma, "Sandstone", "Grès", W, P(PatternKind.Bricks, 4, 8, gap: 0.04, stagger: 0.5, aspect: 2.0, freq: 14, detail: 0.9, octaves: 6), "#C08A5A", "#A56E43", "#8E6B4C", 0.6, 0.35, 0.92, 0.12, 0, 0, MaterialIor.Quartz, 1.1, 2.4, 2.4, "sandstone,red stone,warm stone,orange stone", "grès,pierre rouge,pierre chaude,pierre orangée"));
		l.Add(Mk("marble-white", ma, "White marble", "Marbre blanc", W | F, P(PatternKind.Marble, 2, 1, freq: 3, aux: 0.7, contrast: 0.6, detail: 0.6), "#EEEBE6", "#D9D5CE", null, 0.3, 0.3, 0.12, 0.05, 0, 0, MaterialIor.Calcite, 0.1, 2.0, 2.0, "marble,white marble,polished,veined,luxury,carrara", "marbre,marbre blanc,poli,veiné,carrare"));
		l.Add(Mk("granite-polished", ma, "Polished granite", "Granit poli", W | F, P(PatternKind.Speckle, 256, 1, freq: 4, contrast: 0.5, detail: 1.0, aux2: 0.4), "#5E5F63", "#3C3D40", null, 0.6, 0.4, 0.15, 0.05, 0, 0, MaterialIor.Feldspar, 0.15, 1.0, 1.0, "granite,polished granite,countertop,dark stone,black granite", "granit,granit poli,plan de travail,pierre sombre"));
		l.Add(Mk("plaster-white", ma, "White plaster", "Enduit blanc", W, P(PatternKind.Blotch, 1, 1, freq: 5, octaves: 6, contrast: 0.3, detail: 0.8), "#EFEBE3", "#E0DACF", null, 0.4, 0.12, 0.93, 0.05, 0, 0, MaterialIor.Gypsum, 0.45, 2.0, 2.0, "plaster,render,stucco,white wall,whitewash,painted wall", "enduit,crépi,stuc,mur blanc,chaux,mur peint"));
		l.Add(Mk("plaster-ochre", ma, "Ochre plaster", "Enduit ocre", W, P(PatternKind.Blotch, 1, 1, freq: 5, octaves: 6, contrast: 0.5, detail: 0.8), "#D1A55E", "#B98A47", null, 0.5, 0.18, 0.93, 0.05, 0, 0, MaterialIor.Gypsum, 0.5, 2.0, 2.0, "ochre,yellow plaster,stucco,tuscan,warm wall,sand render", "ocre,enduit jaune,stuc,mur chaud,crépi sable"));
		l.Add(Mk("plaster-grey", ma, "Grey render", "Crépi gris", W, P(PatternKind.Speckle, 192, 1, freq: 5, contrast: 0.4, detail: 1.0), "#A4A29B", "#8A8880", null, 0.4, 0.2, 0.95, 0.05, 0, 0, MaterialIor.Cement, 0.9, 2.0, 2.0, "grey render,roughcast,pebbledash,cement render,grey wall", "crépi gris,enduit gris,mortier,mur gris"));
		l.Add(Mk("tile-terracotta", ma, "Terracotta tiles", "Carreaux de terre cuite", F | W, P(PatternKind.Bricks, 4, 4, gap: 0.05, stagger: 0.0, aspect: 1.0, freq: 12, detail: 0.9), "#B5613A", "#9A4E2C", "#9E9585", 0.6, 0.3, 0.8, 0.12, 0, 0, MaterialIor.FiredClay, 0.7, 1.2, 1.2, "terracotta,floor tile,clay tile,red tile,tiled floor", "terre cuite,carrelage,tomette,carreau rouge,sol carrelé"));
		l.Add(Mk("tile-ceramic", ma, "White ceramic tiles", "Carrelage blanc", W | F, P(PatternKind.Bricks, 8, 8, gap: 0.05, stagger: 0.0, aspect: 1.0, freq: 8, detail: 0.2), "#F1F1EE", "#E4E4E0", "#B9B8B2", 0.2, 0.06, 0.18, 0.05, 0, 0, MaterialIor.Glaze, 0.25, 2.0, 2.0, "ceramic,tile,tiles,white tile,bathroom,kitchen,glazed", "céramique,carrelage,faïence,carreaux blancs,salle de bain,cuisine,émaillé"));

		// ---- roofs
		l.Add(Mk("roof-clay-tiles", ro, "Clay roof tiles", "Tuiles en terre cuite", R, P(PatternKind.RoofTiles, 6, 8, gap: 0.05, stagger: 0.5, freq: 14, detail: 0.9, aux: 0.6, aux2: 0.6, jitter: 0.8), "#B5532F", "#8A3B22", "#4A2A1E", 0.6, 0.3, 0.8, 0.15, 0, 0, MaterialIor.FiredClay, 1.5, 1.5, 2.24, "roof,tiles,clay tiles,red roof,pantile,terracotta roof,roofing", "toit,tuiles,tuiles rouges,toiture,tuile canal,tuile romane"));
		l.Add(Mk("roof-clay-plain", ro, "Plain clay tiles", "Tuiles plates", R, P(PatternKind.RoofTiles, 12, 12, gap: 0.04, stagger: 0.5, freq: 14, detail: 0.9, aux: 0.0, aux2: 0.8, jitter: 0.6), "#A9482B", "#7B3320", "#3E2318", 0.6, 0.3, 0.82, 0.15, 0, 0, MaterialIor.FiredClay, 1.1, 1.8, 2.0, "plain tiles,flat tiles,beaver tail,clay roof,small tiles", "tuiles plates,tuiles mécaniques,petit moule,toit en tuiles"));
		l.Add(Mk("roof-slate", ro, "Slate roof", "Toiture en ardoise", R, P(PatternKind.RoofTiles, 4, 8, gap: 0.03, stagger: 0.5, freq: 14, detail: 0.9, aux: 0.0, aux2: 0.9, jitter: 0.5), "#4A525C", "#363C45", "#23272C", 0.6, 0.3, 0.55, 0.2, 0, 0, MaterialIor.Slate, 0.9, 1.2, 2.0, "slate,slate roof,grey roof,dark roof,roofing,ardoise", "ardoise,toit en ardoise,toit gris,toiture sombre"));
		l.Add(Mk("roof-shingle", ro, "Asphalt shingles", "Bardeaux d'asphalte", R, P(PatternKind.RoofTiles, 4, 12, gap: 0.02, stagger: 0.5, freq: 40, detail: 1.0, aux: 0.0, aux2: 0.7, jitter: 0.4), "#4F4B47", "#3A3733", "#2A2826", 0.5, 0.35, 0.95, 0.05, 0, 0, MaterialIor.Bitumen, 0.8, 1.6, 1.7, "shingles,asphalt shingles,roof shingles,american roof,grey roof", "bardeaux,bardeaux d'asphalte,toit américain,toit gris"));
		l.Add(Mk("roof-metal-seam", ro, "Standing seam metal roof", "Toiture en zinc à joints debout", R, P(PatternKind.Ribs, 6, 1, aux: 1.0, detail: 0.6, contrast: 0.2), "#7C8791", "#6A747D", null, 0.2, 0.15, 0.4, 0.1, 0.9, 0, MaterialIor.Paint, 0.8, 2.7, 2.7, "metal roof,zinc roof,standing seam,steel roof,seam roof", "toit en zinc,toiture métallique,joint debout,bac acier"));
		l.Add(Mk("roof-concrete-tiles", ro, "Concrete roof tiles", "Tuiles en béton", R, P(PatternKind.RoofTiles, 6, 8, gap: 0.04, stagger: 0.5, freq: 14, detail: 0.9, aux: 0.35, aux2: 0.55, jitter: 0.5), "#6F6A66", "#585450", "#33302E", 0.5, 0.25, 0.9, 0.1, 0, 0, MaterialIor.Cement, 1.1, 1.8, 2.24, "concrete tiles,grey tiles,grey roof,roof tiles", "tuiles en béton,tuiles grises,toit gris"));
		l.Add(Mk("roof-green", ro, "Green roof (sedum)", "Toiture végétalisée", R, P(PatternKind.Blotch, 1, 1, freq: 12, octaves: 6, contrast: 1.0, detail: 1.0), "#6A8A3E", "#A25E52", null, 0.6, 0.45, 0.97, 0.05, 0, 0, MaterialIor.Vegetation, 1.0, 1.5, 1.5, "green roof,sedum,living roof,vegetated roof,eco roof", "toiture végétalisée,toit vert,sedum,toit vivant"));
		l.Add(Mk("roof-gravel", ro, "Gravel flat roof", "Toiture gravillonnée", R, P(PatternKind.Stones, 36, 36, gap: 0.02, jitter: 1.0, dome: 1.0, freq: 36, detail: 0.9), "#8E8A83", "#5F5B55", "#3A3733", 0.9, 0.3, 0.92, 0.1, 0, 0, MaterialIor.Feldspar, 1.2, 1.0, 1.0, "flat roof,gravel roof,ballast,tar and gravel", "toit plat,gravillons,toiture terrasse,lestage"));
		l.Add(Mk("roof-membrane", ro, "Roofing membrane", "Étanchéité de toiture", R, P(PatternKind.Blotch, 1, 1, freq: 5, octaves: 5, contrast: 0.3, detail: 0.6), "#3E4246", "#2D3033", null, 0.3, 0.18, 0.75, 0.1, 0, 0, MaterialIor.Rubber, 0.4, 2.0, 2.0, "membrane,epdm,flat roof,black roof,bitumen", "membrane,epdm,toit plat,toiture noire,bitume"));
		l.Add(Mk("roof-thatch", ro, "Thatch", "Chaume", R, P(PatternKind.Brushed, 1, 256, detail: 1.0, contrast: 0.8), "#B59A5A", "#8B7440", null, 0.6, 0.5, 0.97, 0.05, 0, 0, MaterialIor.Cellulose, 1.4, 2.0, 2.0, "thatch,straw roof,reed,cottage roof,hay", "chaume,toit de chaume,roseau,chaumière"));

		// ---- wood
		l.Add(Mk("wood-oak-planks", wo, "Oak floorboards", "Parquet en chêne", F | W, P(PatternKind.Planks, 2, 10, gap: 0.09, aspect: 8.57, aux: 3.0, detail: 0.8), "#B58A55", "#9A7040", "#2E2218", 0.55, 0.3, 0.55, 0.15, 0, 0, MaterialIor.Cellulose, 0.5, 2.4, 1.4, "oak,parquet,floor,floorboards,hardwood,wood floor,wooden", "chêne,parquet,plancher,lames,bois dur,sol en bois"));
		l.Add(Mk("wood-pine", wo, "Pine boards", "Planches de pin", F | W, P(PatternKind.Planks, 2, 8, gap: 0.09, aspect: 10.0, aux: 4.0, detail: 0.9), "#D2A86A", "#B98C4E", "#3A2B1B", 0.5, 0.35, 0.65, 0.15, 0, 0, MaterialIor.Cellulose, 0.6, 2.4, 1.2, "pine,boards,planks,light wood,softwood,timber,wood", "pin,planches,bois clair,résineux,bois,madriers"));
		l.Add(Mk("wood-walnut", wo, "Walnut", "Noyer", F | W, P(PatternKind.Planks, 2, 8, gap: 0.08, aspect: 10.0, aux: 3.0, detail: 0.9), "#5E3F2A", "#472E1E", "#1E140D", 0.5, 0.35, 0.45, 0.15, 0, 0, MaterialIor.Cellulose, 0.4, 2.4, 1.2, "walnut,dark wood,brown wood,furniture,mahogany", "noyer,bois foncé,bois brun,meuble,acajou"));
		l.Add(Mk("wood-cladding", wo, "Vertical wood cladding", "Bardage bois vertical", W, P(PatternKind.Planks, 2, 10, gap: 0.09, aspect: 8.57, aux: 3.0, detail: 0.9, vertical: true), "#A67B4E", "#8A6238", "#2B1F15", 0.5, 0.35, 0.8, 0.12, 0, 0, MaterialIor.Cellulose, 0.8, 1.4, 2.4, "cladding,wood cladding,timber facade,boards,larch,cedar,wooden wall", "bardage,bardage bois,façade bois,planches,mélèze,cèdre,mur en bois"));
		l.Add(Mk("wood-weathered", wo, "Weathered grey wood", "Bois grisé", W | F, P(PatternKind.Planks, 2, 8, gap: 0.1, aspect: 10.0, aux: 3.0, detail: 1.0), "#8D8A83", "#6E6B64", "#2F2D29", 0.5, 0.4, 0.95, 0.1, 0, 0, MaterialIor.Cellulose, 1.0, 2.4, 1.2, "weathered,grey wood,old wood,silver,barn,driftwood,rustic", "bois grisé,vieux bois,patiné,grange,bois flotté,rustique"));
		l.Add(Mk("wood-decking", wo, "Timber decking", "Terrasse en bois", F, P(PatternKind.Planks, 2, 8, gap: 0.14, aspect: 12.0, aux: 2.0, detail: 0.8), "#9B6E45", "#7D5532", "#1C140E", 0.5, 0.3, 0.75, 0.12, 0, 0, MaterialIor.Cellulose, 0.8, 2.4, 1.2, "decking,deck,terrace,boardwalk,patio,wooden deck", "terrasse,platelage,deck,promenade,lames de terrasse"));

		// ---- metal
		l.Add(Mk("steel-brushed", me, "Brushed steel", "Acier brossé", W | R | F, P(PatternKind.Brushed, 1, 160, detail: 0.9, contrast: 0.2), "#B9BCC0", "#9FA3A8", null, 0.2, 0.2, 0.32, 0.08, 1.0, 0, MaterialIor.ConductorCoat, 0.25, 1.0, 1.0, "steel,stainless,brushed,metal,silver,inox", "acier,inox,brossé,métal,argent"));
		l.Add(Mk("aluminium", me, "Aluminium", "Aluminium", W | R, P(PatternKind.Brushed, 1, 96, detail: 0.6, contrast: 0.15), "#D2D5D8", "#BEC2C6", null, 0.15, 0.15, 0.28, 0.06, 1.0, 0, MaterialIor.ConductorCoat, 0.2, 1.0, 1.0, "aluminium,aluminum,light metal,silver,alloy,window frame", "aluminium,métal clair,argent,alliage,cadre de fenêtre"));
		l.Add(Mk("copper-new", me, "New copper", "Cuivre neuf", W | R, P(PatternKind.Brushed, 1, 128, detail: 0.7, contrast: 0.3), "#C8754F", "#B05F3C", null, 0.3, 0.2, 0.3, 0.08, 1.0, 0, MaterialIor.ConductorCoat, 0.25, 1.0, 1.0, "copper,bronze,orange metal,new copper,shiny", "cuivre,bronze,métal orangé,cuivre neuf,brillant"));
		l.Add(Mk("copper-patina", me, "Copper patina", "Cuivre patiné", W | R, P(PatternKind.Blotch, 1, 1, freq: 9, octaves: 6, contrast: 0.9, detail: 0.9), "#5FA593", "#3E7F72", null, 0.7, 0.4, 0.62, 0.2, 0.35, 0, MaterialIor.CopperPatina, 0.9, 1.5, 1.5, "patina,verdigris,green copper,oxidised,church roof,old copper", "patine,vert-de-gris,cuivre vert,oxydé,toit d'église,vieux cuivre"));
		l.Add(Mk("steel-corrugated", me, "Corrugated steel", "Tôle ondulée", W | R, P(PatternKind.Ribs, 10, 1, aux: 0.0, detail: 0.7, contrast: 0.4), "#9BA3A8", "#7C858B", null, 0.3, 0.25, 0.5, 0.15, 0.85, 0, MaterialIor.ConductorCoat, 1.3, 1.8, 1.8, "corrugated,sheet metal,tin,galvanised,shed,iron roof,roof sheet", "tôle ondulée,tôle,bac acier,galvanisé,hangar,toit en tôle"));
		l.Add(Mk("iron-rusted", me, "Rusted iron", "Fer rouillé", W | R, P(PatternKind.Blotch, 1, 1, freq: 6, octaves: 6, contrast: 1.0, detail: 1.0), "#8A4B2A", "#4F2F1F", null, 0.8, 0.5, 0.88, 0.2, 0.3, 0, MaterialIor.IronOxide, 1.4, 1.5, 1.5, "rust,rusty,rusted,corten,weathering steel,old iron,oxidised", "rouille,rouillé,corten,acier patiné,vieux fer,oxydé"));
		l.Add(Mk("zinc", me, "Zinc", "Zinc", R | W, P(PatternKind.Blotch, 1, 1, freq: 6, octaves: 5, contrast: 0.35, detail: 0.6), "#8E979F", "#767F87", null, 0.3, 0.2, 0.45, 0.12, 0.9, 0, MaterialIor.ConductorCoat, 0.3, 2.0, 2.0, "zinc,grey metal,roof metal,paris roof", "zinc,métal gris,toit en zinc,toit parisien"));
		l.Add(Mk("brass", me, "Brass", "Laiton", W, P(PatternKind.Brushed, 1, 128, detail: 0.7, contrast: 0.25), "#C9A24E", "#AE8838", null, 0.25, 0.2, 0.3, 0.08, 1.0, 0, MaterialIor.ConductorCoat, 0.2, 1.0, 1.0, "brass,gold,yellow metal,golden,brass fitting", "laiton,or,métal jaune,doré"));
		l.Add(Mk("steel-painted", me, "Dark painted steel", "Acier peint anthracite", W | R, P(PatternKind.Blotch, 1, 1, freq: 5, octaves: 4, contrast: 0.15, detail: 0.4), "#383C41", "#2D3034", null, 0.2, 0.1, 0.45, 0.08, 0.7, 0, MaterialIor.Paint, 0.15, 2.0, 2.0, "painted steel,anthracite,dark metal,black metal,powder coated,charcoal", "acier peint,anthracite,métal sombre,thermolaqué,noir"));

		// ---- glass
		l.Add(Mk("glass-clear", gl, "Clear glass", "Verre clair", SurfaceUse.Glass, P(PatternKind.Glass, 1, 1, freq: 3, detail: 0.6), "#DCEBEE", "#C9DDE2", null, 0.2, 0.1, 0.03, 0.02, 0, 0.88, 1.52, 0.0, 2.0, 2.0, "glass,clear glass,window,pane,glazing,transparent", "verre,verre clair,fenêtre,vitre,vitrage,transparent"));
		l.Add(Mk("glass-blue", gl, "Blue-tinted glass", "Verre teinté bleu", SurfaceUse.Glass, P(PatternKind.Glass, 1, 1, freq: 3, detail: 0.6), "#7FA9C8", "#6A95B6", null, 0.2, 0.1, 0.03, 0.02, 0, 0.72, 1.52, 0.0, 2.0, 2.0, "blue glass,tinted glass,office glass,curtain wall,reflective blue,glazing", "verre bleu,verre teinté,mur-rideau,vitrage bleu,façade vitrée"));
		l.Add(Mk("glass-green", gl, "Green-tinted glass", "Verre teinté vert", SurfaceUse.Glass, P(PatternKind.Glass, 1, 1, freq: 3, detail: 0.6), "#8DB8A2", "#789F8B", null, 0.2, 0.1, 0.03, 0.02, 0, 0.75, 1.52, 0.0, 2.0, 2.0, "green glass,tinted glass,bottle,solar glass", "verre vert,verre teinté,vitrage vert"));
		l.Add(Mk("glass-frosted", gl, "Frosted glass", "Verre dépoli", SurfaceUse.Glass, P(PatternKind.Glass, 1, 1, freq: 6, detail: 1.0), "#E3EEF0", "#D2E0E3", null, 0.3, 0.15, 0.6, 0.15, 0, 0.55, 1.52, 0.1, 2.0, 2.0, "frosted,opaque glass,obscure,privacy,satin glass,etched", "dépoli,verre opaque,satiné,intimité,sablé"));
		l.Add(Mk("glass-mirror", gl, "Mirror glass", "Verre miroir", SurfaceUse.Glass, P(PatternKind.Glass, 1, 1, freq: 3, detail: 0.3), "#C5D2DA", "#B0C0CB", null, 0.1, 0.05, 0.02, 0.01, 1.0, 0.0, 1.52, 0.0, 2.0, 2.0, "mirror,mirrored glass,reflective,silver glass,one-way", "miroir,verre miroir,réfléchissant,glace sans tain"));

		// ---- paving and roads
		l.Add(Mk("asphalt-new", pa, "New asphalt", "Asphalte neuf", G | F, P(PatternKind.Speckle, 256, 1, freq: 5, contrast: 0.25, detail: 1.0, aux2: 0.25), "#3A3B3D", "#2B2C2E", null, 0.3, 0.25, 0.92, 0.08, 0, 0, MaterialIor.Bitumen, 0.8, 2.0, 2.0, "asphalt,tarmac,road,black road,street,bitumen,blacktop,parking", "asphalte,bitume,route,chaussée,rue,enrobé,parking,goudron"));
		l.Add(Mk("asphalt-worn", pa, "Worn asphalt", "Asphalte usé", G | F, P(PatternKind.Speckle, 256, 1, freq: 6, contrast: 0.6, detail: 1.0, aux: 0.5, aux2: 0.4), "#5A5B5C", "#444546", null, 0.4, 0.35, 0.9, 0.12, 0, 0, MaterialIor.Bitumen, 1.1, 2.0, 2.0, "old asphalt,cracked road,worn tarmac,grey road,weathered road", "asphalte usé,route fissurée,vieux bitume,route grise"));
		l.Add(Mk("concrete-paving", pa, "Concrete paving slabs", "Dalles de béton", F | G, P(PatternKind.Bricks, 4, 4, gap: 0.03, stagger: 0.0, aspect: 1.0, freq: 10, detail: 0.7), "#B3B1AB", "#9C9A94", "#6E6C67", 0.5, 0.25, 0.88, 0.1, 0, 0, MaterialIor.Cement, 0.7, 2.0, 2.0, "paving,slabs,pavement,sidewalk,footpath,concrete slabs,plaza,floor", "dalles,trottoir,pavage,béton,place,sol"));
		l.Add(Mk("pavers-brick", pa, "Brick pavers", "Pavés en brique", G | F, P(PatternKind.Bricks, 12, 24, gap: 0.12, stagger: 0.5, aspect: 2.0, freq: 24, detail: 0.9), "#9E4E37", "#74392A", "#6E675B", 0.6, 0.3, 0.88, 0.12, 0, 0, MaterialIor.FiredClay, 0.9, 1.2, 1.2, "brick paving,pavers,herringbone,red paving,courtyard,driveway", "pavés en brique,pavage rouge,cour,allée,clinker"));
		l.Add(Mk("pavers-grey", pa, "Grey paving stones", "Pavés gris", G | F, P(PatternKind.Bricks, 8, 16, gap: 0.08, stagger: 0.5, aspect: 2.0, freq: 24, detail: 0.9), "#8D8E8C", "#6F706E", "#55564F", 0.6, 0.3, 0.9, 0.12, 0, 0, MaterialIor.Cement, 0.9, 1.6, 1.6, "grey pavers,concrete pavers,street paving,paving stones,sett", "pavés gris,pavage,pavés béton,rue pavée"));
		l.Add(Mk("cobblestone", pa, "Cobblestones", "Pavés de grès", G | F, P(PatternKind.Stones, 12, 12, gap: 0.22, jitter: 0.7, dome: 0.9, freq: 20, detail: 0.9), "#8C867C", "#615C53", "#2F2C27", 0.9, 0.3, 0.88, 0.15, 0, 0, MaterialIor.Feldspar, 1.7, 1.5, 1.5, "cobblestone,cobbles,old street,setts,old town,historic paving", "pavés,pavés de grès,vieille rue,vieille ville,pavage ancien"));
		l.Add(Mk("flagstone", pa, "Flagstones", "Dalles de pierre", G | F, P(PatternKind.Stones, 5, 5, gap: 0.16, jitter: 0.85, dome: 0.1, freq: 12, detail: 0.9), "#A39B8B", "#7D7566", "#4B463D", 0.8, 0.3, 0.9, 0.12, 0, 0, MaterialIor.Quartz, 1.0, 2.5, 2.5, "flagstone,crazy paving,stone slabs,garden path,patio", "dalles de pierre,opus incertum,allée de jardin,terrasse en pierre"));
		l.Add(Mk("track-red", pa, "Running track", "Piste d'athlétisme", G | F, P(PatternKind.Stones, 64, 64, gap: 0.0, jitter: 1.0, dome: 0.8, freq: 32, detail: 0.8), "#B2432F", "#9A3626", null, 0.4, 0.2, 0.92, 0.08, 0, 0, MaterialIor.Rubber, 0.6, 1.0, 1.0, "running track,athletics,sports surface,red track,playground,tartan", "piste d'athlétisme,surface sportive,piste rouge,aire de jeux"));

		// ---- finishes and misc
		l.Add(Mk("paint-white", fi, "White paint", "Peinture blanche", W, P(PatternKind.Blotch, 1, 1, freq: 4, octaves: 4, contrast: 0.1, detail: 0.3), "#F4F4F1", "#EAEAE6", null, 0.2, 0.05, 0.6, 0.05, 0, 0, MaterialIor.Paint, 0.1, 2.0, 2.0, "white paint,painted,white wall,matt white,wall", "peinture blanche,peint,mur blanc,blanc mat,mur"));
		l.Add(Mk("plastic-white", fi, "White plastic", "Plastique blanc", W | R, P(PatternKind.Blotch, 1, 1, freq: 4, octaves: 3, contrast: 0.05, detail: 0.15), "#F0F0EE", "#E6E6E3", null, 0.1, 0.03, 0.35, 0.03, 0, 0, MaterialIor.Plastic, 0.05, 1.0, 1.0, "plastic,white plastic,pvc,upvc,window frame,cladding", "plastique,pvc,blanc,cadre pvc,bardage pvc"));
		l.Add(Mk("rubber-black", fi, "Black rubber", "Caoutchouc noir", F | G, P(PatternKind.Stones, 48, 48, gap: 0.0, jitter: 1.0, dome: 0.7, freq: 24, detail: 0.6), "#232323", "#171717", null, 0.3, 0.15, 0.85, 0.08, 0, 0, MaterialIor.Rubber, 0.7, 1.0, 1.0, "rubber,black rubber,mat,playground surface,tyre", "caoutchouc,noir,tapis,sol souple,pneu"));
		l.Add(Mk("carpet-grey", fi, "Grey carpet", "Moquette grise", F, P(PatternKind.Weave, 48, 48, detail: 1.0), "#8A8C90", "#6F7175", null, 0.4, 0.3, 0.98, 0.02, 0, 0, MaterialIor.Fibre, 0.8, 1.0, 1.0, "carpet,rug,grey carpet,floor,office carpet,moquette", "moquette,tapis,sol,moquette grise,bureau"));
		l.Add(Mk("fabric-linen", fi, "Linen fabric", "Toile de lin", W | F, P(PatternKind.Weave, 64, 64, detail: 0.8), "#CDBFA4", "#B8A98B", null, 0.4, 0.25, 0.95, 0.03, 0, 0, MaterialIor.Cellulose, 0.6, 0.5, 0.5, "linen,fabric,cloth,textile,canvas,awning", "lin,tissu,toile,textile,store,auvent"));
		l.Add(Mk("artificial-turf", fi, "Artificial turf", "Gazon synthétique", G | F, P(PatternKind.Weave, 96, 96, detail: 1.0), "#2F8F3A", "#237A2E", null, 0.5, 0.35, 0.85, 0.08, 0, 0, MaterialIor.Polyethylene, 0.9, 0.5, 0.5, "artificial turf,astroturf,synthetic grass,sports pitch,fake grass,football pitch", "gazon synthétique,pelouse artificielle,terrain de sport,synthétique,terrain de foot"));

		return l;
	}
}
