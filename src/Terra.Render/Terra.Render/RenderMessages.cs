using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Render;

/// <summary>
/// Messages 1080 to 1099 (rendering and scene export). The English templates below are copied into the string tables (msg.Exxxx.en, with French text in msg.Exxxx.text and .fix);
/// a test keeps the three in step. Placeholders are {0}, {1} ...
/// </summary>
public static class RenderMessages
{
	/// <summary>Code, severity, English text template, English fix template. The French texts are in the string tables.</summary>
	public static readonly IReadOnlyList<(string Code, Severity Severity, string Text, string Fix)> Templates = new List<(string, Severity, string, string)>
	{
		("E1080", Severity.Block, "There is nothing to render: the scene has no triangles.", "Build or select some terrain, buildings or trees first, or choose the demo scene."),
		("E1081", Severity.Block, "The camera cannot be used: {0}.", "Choose another view, or move the camera away from its target."),
		("E1082", Severity.Block, "\"{0}\" is not a known {1}.", "Choose one of: {2}."),
		("E1083", Severity.Block, "The file {0} did not pass its own check, so nothing was written ({1}).", "Report this together with the scene; try another format."),
		("E1084", Severity.Block, "The picture size or the quality is out of range: {0}.", "Use a width and height from 16 to 16384 pixels and 1 to 4096 samples."),
		("W1085", Severity.Warn, "The scene was simplified to fit the quality: {0} triangles became {1}.", "Choose the Best quality, or a larger triangle budget, to keep more detail."),
		("W1086", Severity.Warn, "Textures were left out to save time and memory: surfaces show flat colours.", "Choose Good or Best quality for the full materials."),
		("W1087", Severity.Warn, "The sun is {0} degrees below the horizon: the picture shows twilight or night.", "Choose a time of day when the sun is up, or accept the night look."),
		("W1088", Severity.Warn, "{0} objects have no usable geometry and were skipped.", "Check that the objects are meshes, surfaces or solids."),
		("I1089", Severity.Info, "Picture finished: {0} x {1} pixels, {2} samples, {3} second(s).", ""),
		("I1090", Severity.Info, "Scene exported: {0} file(s), {1} triangle(s), {2} material(s).", ""),
		("I1170", Severity.Info, "The file name ends in {1}, so the scene is written as {0} (add --format to choose another).", ""),
		("W1091", Severity.Warn, "The scene has no ground: objects float over the ground colour of the sky.", "Add the terrain, or tick the ground plane."),
		("I1092", Severity.Info, "The render was cancelled; no file was written.", ""),
		("W1093", Severity.Warn, "The estimate is {0} minute(s); this will take a while.", "Try the Draft quality first, or a smaller picture."),
		("E1094", Severity.Block, "The file or folder cannot be written: {0}.", "Choose a folder you can write to and a free file name."),
		("I1095", Severity.Info, "Animation finished: {0} pictures in {1}.", ""),
		("I1096", Severity.Info, "Snow covers {0} percent of the ground at this place and date.", ""),
		("W1097", Severity.Warn, "{0} objects have no material; a neutral grey was used.", "Give them a material with TerrainMaterial."),
		("W1098", Severity.Warn, "The scene has {0} million triangles; the picture needs a lot of memory.", "Choose the Draft quality, which simplifies trees and far objects."),
		("E1099", Severity.Block, "The scene is too large to render here: {0} million triangles.", "Render a smaller area or choose the Draft quality."),
	};

	private static string Fill(string template, object[] args)
	{
		string s = template;
		for (int i = 0; i < args.Length; i++)
		{
			string v = args[i] is double d ? d.ToString("0.##", CultureInfo.InvariantCulture) : Convert.ToString(args[i], CultureInfo.InvariantCulture);
			s = s.Replace("{" + i.ToString(CultureInfo.InvariantCulture) + "}", v);
		}
		// the marks "(s)" stay in the text: MessageLocalization settles them once the language is known ("1 second(s)" is "1 second", "3 second(s)" is "3 seconds")
		return s;
	}

	/// <summary>Builds the message of a code with its arguments; evidence is free text.</summary>
	public static Msg Make(string code, string evidence, params object[] args)
	{
		foreach ((string c, Severity sev, string text, string fix) in Templates)
		{
			if (c == code)
			{
				return new Msg(code, sev, Fill(text, args), evidence ?? "", Fill(fix, args));
			}
		}
		throw new ArgumentException("unknown render message " + code);
	}

	public static Msg E1080() => Make("E1080", "");

	public static Msg E1081(string why) => Make("E1081", "", why);

	public static Msg E1082(string value, string what, string choices) => Make("E1082", "", value, what, choices);

	public static Msg E1083(string file, string why) => Make("E1083", "", file, why);

	public static Msg E1084(string why) => Make("E1084", "", why);

	public static Msg W1085(long from, long to) => Make("W1085", "", from.ToString(CultureInfo.InvariantCulture), to.ToString(CultureInfo.InvariantCulture));

	public static Msg W1086() => Make("W1086", "");

	public static Msg W1087(double degrees) => Make("W1087", "", Math.Abs(degrees));

	public static Msg W1088(int n) => Make("W1088", "", n.ToString(CultureInfo.InvariantCulture));

	public static Msg I1089(int w, int h, int spp, double seconds) => Make("I1089", "", w.ToString(CultureInfo.InvariantCulture), h.ToString(CultureInfo.InvariantCulture), spp.ToString(CultureInfo.InvariantCulture), seconds.ToString("0.#", CultureInfo.InvariantCulture));

	public static Msg I1090(int files, long triangles, int materials) => Make("I1090", "", files.ToString(CultureInfo.InvariantCulture), triangles.ToString("N0", CultureInfo.InvariantCulture), materials.ToString(CultureInfo.InvariantCulture));

	/// <summary>The scene format was taken from the extension of the file name (render export without --format).</summary>
	public static Msg I1170(string format, string extension) => Make("I1170", "", format, extension);

	public static Msg W1091() => Make("W1091", "");

	public static Msg I1092() => Make("I1092", "");

	public static Msg W1093(double minutes) => Make("W1093", "", minutes.ToString("0", CultureInfo.InvariantCulture));

	public static Msg E1094(string why) => Make("E1094", "", why);

	public static Msg I1095(int frames, string folder) => Make("I1095", "", frames.ToString(CultureInfo.InvariantCulture), folder);

	public static Msg I1096(double percent) => Make("I1096", "", percent.ToString("0", CultureInfo.InvariantCulture));

	public static Msg W1097(int n) => Make("W1097", "", n.ToString(CultureInfo.InvariantCulture));

	public static Msg W1098(double millions) => Make("W1098", "", millions.ToString("0.#", CultureInfo.InvariantCulture));

	public static Msg E1099(double millions) => Make("E1099", "", millions.ToString("0.#", CultureInfo.InvariantCulture));
}
