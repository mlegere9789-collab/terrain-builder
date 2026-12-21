using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.Render;
using Terra.RhinoRender;
using Terra.RhinoSun;
using Terra.Sun;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Shared flow of the render commands: the dialog when a person is at the keyboard, a command-line menu when scripted, the same actions either way.</summary>
public abstract class RenderCommandBase : TerraCommand
{
	protected abstract RenderAction DefaultAction { get; }

	/// <summary>True for a command that asks nothing and runs with the saved settings (the one-click realistic view).</summary>
	protected virtual bool OneClick => false;

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		Job job = TerraPlugin.Instance.LoadDefaults();
		RenderOptions o = job.Render;
		SunOptions sun = job.Sun;
		RenderAction action = DefaultAction;
		if (OneClick)
		{
			Result done = RenderActions.Run(doc, action, o, sun);
			TerraPlugin.Instance.SaveDefaults(job);
			return done;
		}
		if (Ui.Scripted)
		{
			var get = new GetOption();
			get.SetCommandPrompt(Loc.T("render.cmd.pickAction"));
			get.AcceptNothing(true);
			string[] names = Enum.GetNames(typeof(RenderAction));
			var items = new List<Rhino.UI.LocalizeStringPair>();
			foreach (string n in names)
			{
				items.Add(OptionPair.Of(n, Loc.T("render.enum.RenderAction." + n)));
			}
			int listIndex = OptionPair.Added(get.AddOptionList(OptionPair.Of("Action", Loc.T("render.opt.Action")), items, Array.IndexOf(names, action.ToString())), "Action");
			while (true)
			{
				GetResult r = get.Get();
				if (r == GetResult.Option)
				{
					if (get.OptionIndex() == listIndex)
					{
						action = (RenderAction)Enum.Parse(typeof(RenderAction), names[get.Option().CurrentListOptionIndex]);
					}
					continue;
				}
				if (r == GetResult.Nothing)
				{
					break;
				}
				return Result.Cancel;
			}
			var entries = RenderOptionMenu.Entries(sun, "sun", RenderWizardModel.PlaceAndTimeFields);
			entries.AddRange(RenderOptionMenu.Entries(o, "render", RenderWizardModel.CommonFields(action)));
			if (!RenderOptionMenu.Run("render.cmd.menu", entries))
			{
				return Result.Cancel;
			}
		}
		else
		{
			System.Drawing.Size size = doc.Views.ActiveView != null ? doc.Views.ActiveView.ActiveViewport.Size : new System.Drawing.Size(16, 9);
			double aspect = size.Height > 0 ? (double)size.Width / size.Height : 16.0 / 9.0;
			var dialog = new RenderDialog(o, sun, opts => RhinoSunSite.Read(doc, opts), () => RhinoRenderScene.EstimateTriangles(RhinoRenderScene.Visible(doc)), aspect, action);
			bool run = dialog.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow);
			if (!run)
			{
				return Result.Cancel;
			}
			action = dialog.Action;
		}
		TerraPlugin.Instance.SaveDefaults(job);
		return RenderActions.Run(doc, action, o, sun);
	}
}

/// <summary>A realistic lit picture of the model: any place on Earth, any date and time, sun, sky, materials, trees, people and snow.</summary>
public sealed class TerrainRenderImage : RenderCommandBase
{
	public override string EnglishName => "TerrainRenderImage";

	protected override RenderAction DefaultAction => RenderAction.Image;
}

/// <summary>A turntable, a year of seasons or a day of moving shadows as numbered pictures and an animated PNG.</summary>
public sealed class TerrainRenderAnimation : RenderCommandBase
{
	public override string EnglishName => "TerrainRenderAnimation";

	protected override RenderAction DefaultAction => RenderAction.Animation;
}

/// <summary>The model, its materials, the sun and the camera as a glTF, GLB, USDZ or USDA file for web, Apple and game viewers.</summary>
public sealed class TerrainExportScene : RenderCommandBase
{
	public override string EnglishName => "TerrainExportScene";

	protected override RenderAction DefaultAction => RenderAction.Export;
}

/// <summary>Puts the sun and the sky of the chosen place and moment into the Rhino file and shows the view as Rendered or Raytraced.</summary>
public sealed class TerrainLook : RenderCommandBase
{
	public override string EnglishName => "TerrainLook";

	protected override RenderAction DefaultAction => RenderAction.Look;
}

/// <summary>Colours every object by the level of detail the render would give it from the current view.</summary>
public sealed class TerrainLodView : RenderCommandBase
{
	public override string EnglishName => "TerrainLodView";

	protected override RenderAction DefaultAction => RenderAction.LodView;
}

/// <summary>A picture of the active Rhino view that gets sharper while you look at it: it starts again when you move the view or change the sun, and it is progressive rendering on the processor, not a real-time engine.</summary>
public sealed class TerrainRenderLive : RenderCommandBase
{
	public override string EnglishName => "TerrainRenderLive";

	protected override RenderAction DefaultAction => RenderAction.Live;
}

/// <summary>One click: the sun for the place and the date, a clean sky, automatic exposure and textures, the Rhino view in that light and the live picture.</summary>
public sealed class TerrainRealistic : RenderCommandBase
{
	public override string EnglishName => "TerrainRealistic";

	protected override RenderAction DefaultAction => RenderAction.Realistic;

	protected override bool OneClick => true;
}
