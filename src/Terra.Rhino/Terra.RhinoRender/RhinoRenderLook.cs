using System;
using System.IO;
using Rhino;
using Rhino.Display;
using Terra.Core;
using Terra.Materials;
using Terra.Render;
using Terra.RhinoBuild;
using Terra.RhinoSun;

namespace Terra.RhinoRender;

/// <summary>The real-time look: the Rhino sun and sky of the render's place and moment, and a Rendered or Raytraced view (compile-only shell; the numbers come from <see cref="LookPlan"/>).</summary>
public static class RhinoRenderLook
{
	/// <summary>Applies the look. Returns what could not be done (for example no sun object), as resource keys.</summary>
	public static string[] Apply(RhinoDoc doc, LookPlan plan, RenderOptions o, string cacheFolder)
	{
		System.Collections.Generic.List<string> problems = new System.Collections.Generic.List<string>();
		if (o.LookSun && !RhinoSunApply.Apply(doc, plan.Sun))
		{
			problems.Add("render.cmd.look.noSun");
		}
		if (o.LookSky)
		{
			SkySpec spec = plan.Sky.Clone();
			spec.Exposure = Math.Pow(2.0, o.ExposureEv);
			SkyImage img = SkyBaker.Bake(spec, 1024);
			RhinoMaterials.SetSky(doc, img, cacheFolder, true);
		}
		RhinoView view = doc.Views.ActiveView;
		if (view != null)
		{
			DisplayModeDescription mode = DisplayModeDescription.FindByName(o.LookMode == RenderLookMode.Raytraced ? "Raytraced" : "Rendered");
			if (mode != null)
			{
				view.ActiveViewport.DisplayMode = mode;
			}
			else
			{
				problems.Add("render.cmd.look.noMode");
			}
		}
		doc.Views.Redraw();
		return problems.ToArray();
	}
}
