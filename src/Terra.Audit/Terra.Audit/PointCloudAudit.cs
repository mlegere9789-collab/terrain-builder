using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;

namespace Terra.Audit;

public static class PointCloudAudit
{
	private static string ClassCount(long count)
	{
		return Localization.French ? FrFormat.Count(count) : count.ToString("N0", CultureInfo.InvariantCulture);
	}

	private static string F(double v, int d = 2)
	{
		return v.ToString("F" + d, FrFormat.RunCulture);
	}

	public static List<AuditItem> Items(IReadOnlyList<CloudInfo> clouds, AuditOptions opt, ISet<int> selected)
	{
		List<AuditItem> list = new List<AuditItem>();
		List<CloudInfo> list2 = clouds.Where((CloudInfo c) => c.LoadError == null).ToList();
		foreach (CloudInfo item in clouds.Where((CloudInfo c) => c.LoadError != null))
		{
			list.Add(new AuditItem("A-01", "File integrity: " + item.Name, "BLOCK", item.LoadError.Text + " " + item.LoadError.Evidence, item.LoadError));
		}
		if (list2.Count > 0 && list2.Count == clouds.Count)
		{
			list.Add(new AuditItem("A-01", "File integrity (point clouds)", "PASS", Bi.T($"{list2.Count} point-cloud file(s) ({string.Join(", ", list2.Select((CloudInfo c) => c.Family).Distinct())}): headers, records and tables valid; {list2.Sum((CloudInfo c) => (c.PointCount <= 0) ? (c.Header?.PointCount ?? 0) : c.PointCount):N0} points", Terra.Core.FrFormat.Invariant($"{list2.Count} fichier(s) de nuage de points ({string.Join(", ", list2.Select((CloudInfo c) => c.Family).Distinct())}) : en-têtes, enregistrements et tables valides ; {list2.Sum((CloudInfo c) => (c.PointCount <= 0) ? (c.Header?.PointCount ?? 0) : c.PointCount):N0} points"))));
		}
		foreach (CloudInfo item2 in list2.Where((CloudInfo c) => c.MeshFaces > 0))
		{
			bool flag = item2.MeshFaces * 10 >= Math.Max(1L, item2.PointCount);
			list.Add(new AuditItem("A-01", (flag ? "Mesh read as points" : "Faces ignored") + ": " + item2.Name, flag ? "WARN" : "INFO", Bi.T(System.FormattableString.Invariant($"{item2.MeshFaces:N0} faces ignored; the {item2.PointCount:N0} vertices are read as points"), Terra.Core.FrFormat.Invariant($"{item2.MeshFaces:N0} faces ignorées ; les {item2.PointCount:N0} sommets sont lus comme des points")), flag ? ReaderMessages.W338(item2.Name, item2.MeshFaces, item2.PointCount) : null));
		}
		foreach (CloudInfo item3 in list2)
		{
			if (item3.CrsAssumed)
			{
				list.Add(new AuditItem("A-02", "CRS assumed: " + item3.Name, "WARN", Bi.T("the file has no coordinate system; the job's " + item3.Crs + " is used", "le fichier n'a pas de système de coordonnées ; celui du job, " + item3.Crs + ", est utilisé"), InputMessages.W800(item3.Crs, item3.Name)));
			}
			switch (ModelCrs.Classify(item3.Crs))
			{
			case SourceCrsStatus.Missing:
				list.Add(new AuditItem("A-02", "CRS: " + item3.Name, "BLOCK", Bi.T("no coordinate system in the file", "aucun système de coordonnées dans le fichier"), Messages.E201(item3.Name)));
				break;
			case SourceCrsStatus.Unknown:
				list.Add(new AuditItem("A-02", "CRS: " + item3.Name, "BLOCK", Bi.T("unrecognized " + item3.Crs + ": not in the CRS library", "système " + item3.Crs + " non reconnu : il n'est pas dans la bibliothèque"), Messages.E201(item3.Name + ": " + item3.Crs)));
				break;
			case SourceCrsStatus.NotMetric:
				list.Add(new AuditItem("A-02", "CRS: " + item3.Name, "BLOCK", Bi.T(ModelCrs.Describe(item3.Crs) + " is not a plane in metres", Terra.Core.FrenchPhrases.CrsName(ModelCrs.Describe(item3.Crs)) + " n'est pas un plan en mètres"), PolicyMessages.E207(item3.Crs, item3.Name)));
				break;
			case SourceCrsStatus.KnownOther:
				list.Add(new AuditItem("A-02", "CRS: " + item3.Name, "INFO", Bi.T(ModelCrs.Describe(item3.Crs) + ": known to the CRS library", Terra.Core.FrenchPhrases.CrsName(ModelCrs.Describe(item3.Crs)) + " : connu de la bibliothèque"), PolicyMessages.I1120(ModelCrs.Describe(item3.Crs), item3.Name)));
				break;
			}
		}
		List<string> systems = list2.Select((CloudInfo c) => c.Crs).Where((string c) => c.Length > 0).Distinct(StringComparer.Ordinal).ToList();
		if (systems.Count > 1)
		{
			// files in several coordinate systems cannot make one terrain: say which files are in which system (FixZ; the wizard offers to keep one group)
			string groups = string.Join("; ", systems.Select((string s) => ModelCrs.Describe(s) + ": " + string.Join(", ", list2.Where((CloudInfo c) => c.Crs == s).Select((CloudInfo c) => c.Name))));
			list.Add(new AuditItem("A-02", "Same CRS on every point-cloud file", "BLOCK", Bi.T("the files are in different coordinate systems: " + groups, "les fichiers sont dans des systèmes de coordonnées différents : " + groups), PolicyMessages.E1210(systems)));
		}
		if (list2.Count > 0 && !list.Any((AuditItem i) => i.Id == "A-02"))
		{
			list.Add(new AuditItem("A-02", "Embedded CRS present and recognized (point clouds)", "PASS", string.Join(", ", list2.Select((CloudInfo c) => c.Crs).Distinct()) + Bi.T("; basis: ", " ; base : ") + string.Join(" | ", list2.Select((CloudInfo c) => c.CrsBasis).Distinct())));
		}
		List<string> list3 = list2.Select((CloudInfo c) => c.Vertical).Distinct().ToList();
		if (list2.Count > 0)
		{
			list.Add(new AuditItem("A-03", "Vertical datum (point clouds)", (list3.Count == 1 && list3[0].Length > 0) ? "PASS" : ((list3.Count > 1) ? "BLOCK" : "INFO"), (list3.Count > 1) ? (Bi.T("files declare different vertical systems: ", "les fichiers déclarent des systèmes altimétriques différents : ") + string.Join(", ", list3.Select((string v) => (v.Length != 0) ? v : Bi.T("(none)", "(aucun)")))) : ((list3[0].Length > 0) ? list3[0] : Bi.T("not stated in the files; heights are used as delivered and no vertical reference is assumed", "non indiquée dans les fichiers ; les altitudes sont utilisées telles que livrées et aucune référence altimétrique n'est supposée")), (list3.Count > 1) ? Messages.E202(list2.Where((CloudInfo c) => c.Vertical.Length > 0).Select((CloudInfo c) => (c.Vertical, c.Name)), Terra.Geodesy.ModelCrs.Describe) : null));
		}
		list.AddRange(Census(list2, opt, selected));
		List<string> list4 = new List<string>();
		foreach (CloudInfo item4 in list2)
		{
			try
			{
				if (Hashing.Sha256File(item4.Path) != item4.Sha256)
				{
					list4.Add(item4.Name);
				}
			}
			catch (IOException)
			{
				list4.Add(item4.Name + " (unreadable)");
			}
		}
		if (list2.Count > 0)
		{
			list.Add(new AuditItem("A-23", "Hash stability (point clouds)", (list4.Count == 0) ? "PASS" : "BLOCK", (list4.Count == 0) ? Bi.T($"{list2.Count} point-cloud file(s) re-hashed (SHA-256), unchanged", Terra.Core.FrFormat.Invariant($"{list2.Count} fichier(s) de nuage de points re-haché(s) (SHA-256), inchangé(s)")) : (Bi.T("changed since loading: ", "modifiés depuis le chargement : ") + string.Join(", ", list4))));
		}
		return list;
	}

	public static List<AuditItem> Census(IReadOnlyList<CloudInfo> clouds, AuditOptions opt, ISet<int> selected)
	{
		List<AuditItem> list = new List<AuditItem>();
		string text = string.Join(", ", selected.OrderBy((int x) => x));
		foreach (CloudInfo item in clouds.Where((CloudInfo c) => c.Census != null))
		{
			PointCensus j = item.Census;
			double spec = (opt.ExpectedPulseDensity > 0.0) ? opt.ExpectedPulseDensity : (IgnNameParser.TryParse(item.Name, out IgnName _) ? 10.0 : 0.0);
			double num = ((j.MinZ > 3200.0) ? (spec / 2.0) : spec);
			string value = string.Join("; ", from i in Enumerable.Range(0, 256)
				where j.ByClass[i] > 0
				select FrFormat.ForRun($"{i} {PointMessages.ClassName(i)}: {ClassCount(j.ByClass[i])} ({F(100.0 * (double)j.ByClass[i] / (double)Math.Max(1L, j.Total), 1)}{(Localization.French ? "\u00a0%" : "%")}, {F((double)j.ByClass[i] / Math.Max(1E-09, j.AreaM2))}/m2)"));
			long num2 = selected.Sum((int i) => (i < 0 || i >= 256) ? 0 : j.ByClass[i]);
			string evidence = Localization.French ? Terra.Core.FrFormat.Invariant($"{j.Total:N0} points sur {j.AreaM2:N0} m2 = {F(j.PointsPerM2)} points/m2 ; premiers retours (impulsions) {j.FirstReturns:N0} = {F(j.PulsesPerM2)} impulsions/m2{((num > 0.0) ? $" (spécification {F(num, 0)} par m2 [S1])" : "")} ; classes choisies ({text}) : {num2:N0} points = {F((double)num2 / Math.Max(1E-09, j.AreaM2))}/m2 ; retenus {j.Withheld:N0} ; classes : {value}") : System.FormattableString.Invariant($"{j.Total:N0} points over {F(j.AreaM2, 0)} m2 = {F(j.PointsPerM2)} points/m2; first returns (pulses) {j.FirstReturns:N0} = {F(j.PulsesPerM2)} pulses/m2{((num > 0.0) ? $" (specification {F(num, 0)} per m2 [S1])" : "")}; selected classes ({text}): {num2:N0} points = {F((double)num2 / Math.Max(1E-09, j.AreaM2))}/m2; withheld {j.Withheld:N0}; classes: {value}");
			Msg message = null;
			string status;
			if (j.Total == 0L)
			{
				status = "BLOCK";
				message = PointMessages.E133(item.Name, "no points");
			}
			else if (num2 == 0L)
			{
				status = "BLOCK";
				message = PointMessages.E131(text, item.Name);
			}
			else if (j.AreaM2 <= 0.0)
			{
				status = "INFO";
			}
			else if (item.Header == null)
			{
				status = "INFO";
			}
			else if (num <= 0.0)
			{
				status = "INFO";
			}
			else if (j.PulsesPerM2 >= num)
			{
				status = "PASS";
			}
			else if (j.PulsesPerM2 >= 0.5 * num)
			{
				status = "INFO";
			}
			else
			{
				status = "WARN";
				message = PointMessages.W330(j.PulsesPerM2, num, item.Name);
			}
			list.Add(new AuditItem("A-22", "Point-cloud class census: " + item.Name, status, evidence, message));
			if (!item.HasClassification)
			{
				list.Add(new AuditItem("A-22", "No classification: " + item.Name, "WARN", Bi.T($"{item.Family} carries no class field; every point is treated as class {item.ClasslessAs} (Input.ClasslessAs)", Terra.Core.FrFormat.Invariant($"{item.Family} n'a pas de champ de classe ; chaque point est traité comme de classe {item.ClasslessAs} (Input.ClasslessAs)")), InputMessages.W801(item.ClasslessAs, item.Name)));
			}
			if (j.Withheld > 0)
			{
				list.Add(new AuditItem("A-22", "Withheld points: " + item.Name, "INFO", Bi.T(System.FormattableString.Invariant($"{j.Withheld:N0} points flagged withheld are ignored by default"), Terra.Core.FrFormat.Invariant($"{j.Withheld:N0} points marqués « retenus » sont ignorés par défaut")), PointMessages.W332(j.Withheld, item.Name)with
				{
					Severity = Severity.Info
				}));
			}
		}
		if (clouds.All((CloudInfo c) => c.Census == null))
		{
			list.Add(new AuditItem("A-22", "Point-cloud class census", "INFO", Bi.T("no point-cloud input", "aucun nuage de points en entrée")));
		}
		List<int> list2 = selected.Where(delegate(int i)
		{
			bool flag = ((i == 2 || i == 9 || i == 66) ? true : false);
			return !flag;
		}).ToList();
		if (list2.Count > 0 && clouds.Count > 0)
		{
			list.Add(new AuditItem("A-06b", "Point classes (not bare earth)", "WARN", Bi.T("selected classes include ", "les classes choisies comprennent ") + string.Join(", ", list2.OrderBy((int x) => x)), PointMessages.W334(text)));
		}
		return list;
	}

	public static string HtmlSection(IReadOnlyList<CloudInfo>? clouds)
	{
		if (clouds == null || !clouds.Any((CloudInfo c) => c.Census != null))
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder("<h2>" + Bi.T("Point-cloud class census (A-22)", "Recensement des classes du nuage de points (A-22)") + "</h2>");
		foreach (CloudInfo item in clouds.Where((CloudInfo c) => c.Census != null))
		{
			PointCensus census = item.Census;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			stringBuilder3.Append(Localization.French ? Terra.Core.FrFormat.Invariant($"<h3>{E(item.Name)}</h3><p>{census.Total:N0} points, étendue {F(census.AreaM2, 0)} m2, {F(census.PointsPerM2)} points/m2, {census.FirstReturns:N0} premiers retours = {F(census.PulsesPerM2)} impulsions/m2. Format {((E((item.Format.Length > 0) ? item.Format : item.Family)))}, SCR {E(item.Crs)}{((item.CrsAssumed ? " (supposé : le fichier n'en indique pas)" : ""))}.</p>") : System.FormattableString.Invariant($"<h3>{E(item.Name)}</h3><p>{census.Total:N0} points, {F(census.AreaM2, 0)} m2 extent, {F(census.PointsPerM2)} points/m2, {census.FirstReturns:N0} first returns = {F(census.PulsesPerM2)} pulses/m2. Format {((E((item.Format.Length > 0) ? item.Format : item.Family)))}, CRS {E(item.Crs)}{((item.CrsAssumed ? " (assumed: the file states none)" : ""))}.</p>"));
			stringBuilder.Append(Bi.T("<table><tr><th>Class</th><th>Meaning</th><th>Points</th><th>Share</th><th>Per m2</th></tr>", "<table><tr><th>Classe</th><th>Signification</th><th>Points</th><th>Part</th><th>Par m2</th></tr>"));
			for (int i = 0; i < 256; i++)
			{
				if (census.ByClass[i] > 0)
				{
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder4 = stringBuilder2;
					stringBuilder4.Append(System.FormattableString.Invariant($"<tr><td>{i}</td><td>{E(PointMessages.ClassName(i))}</td><td>{census.ByClass[i]:N0}</td><td>{F(100.0 * (double)census.ByClass[i] / (double)Math.Max(1L, census.Total), 1)}%</td><td>{F((double)census.ByClass[i] / Math.Max(1E-09, census.AreaM2))}</td></tr>"));
				}
			}
			stringBuilder.Append("</table>");
		}
		return stringBuilder.ToString();
		static string E(string s)
		{
			return WebUtility.HtmlEncode(s);
		}
	}
}
