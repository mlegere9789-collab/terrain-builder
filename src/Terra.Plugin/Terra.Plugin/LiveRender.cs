using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Terra.Core;
using Terra.Render;
using Terra.RhinoRender;
using Terra.UI;
using IoPath = System.IO.Path;

namespace Terra.Plugin;

/// <summary>
/// The live picture of the active Rhino view (ADD6) and its host: reads the camera of the active view, the sun and the objects of the document for <see cref="LiveRenderWindow"/>, which renders them progressively with the Terra path tracer.
/// Compile-only shell: every decision (restart rules, sample schedule) is in Terra.Render.ProgressiveSession and is tested without Rhino; this class only reads the document (docs/RHINO_VERIFICATION.md CO-68).
/// </summary>
internal sealed class LiveRenderHost : ILiveSource, IDisposable
{
	private readonly RhinoDoc _doc;
	private readonly RenderOptions _o;
	private readonly PlaceRequest _place;
	private CollectedScene _cs;
	private QualityPlan _plan;
	private long _revision;
	private bool _dirty = true;
	private DateTime _lastChange = DateTime.MinValue;

	public LiveRenderHost(RhinoDoc doc, RenderOptions o, PlaceRequest place)
	{
		_doc = doc;
		_o = o;
		_place = place;
		RhinoDoc.AddRhinoObject += OnChanged;
		RhinoDoc.DeleteRhinoObject += OnChanged;
		RhinoDoc.UndeleteRhinoObject += OnChanged;
		RhinoDoc.ReplaceRhinoObject += OnChanged;
		RhinoDoc.ModifyObjectAttributes += OnChanged;
		RhinoDoc.MaterialTableEvent += OnTable;
		RhinoDoc.LayerTableEvent += OnTable;
	}

	private void OnChanged(object sender, RhinoObjectEventArgs e)
	{
		Touch();
	}

	private void OnChanged(object sender, RhinoModifyObjectAttributesEventArgs e)
	{
		Touch();
	}

	private void OnChanged(object sender, RhinoReplaceObjectEventArgs e)
	{
		Touch();
	}

	private void OnTable(object sender, EventArgs e)
	{
		Touch();
	}

	private void Touch()
	{
		_dirty = true;
		_lastChange = DateTime.UtcNow;
	}

	public void Dispose()
	{
		RhinoDoc.AddRhinoObject -= OnChanged;
		RhinoDoc.DeleteRhinoObject -= OnChanged;
		RhinoDoc.UndeleteRhinoObject -= OnChanged;
		RhinoDoc.ReplaceRhinoObject -= OnChanged;
		RhinoDoc.ModifyObjectAttributes -= OnChanged;
		RhinoDoc.MaterialTableEvent -= OnTable;
		RhinoDoc.LayerTableEvent -= OnTable;
	}

	public DateTime LocalNow => _place.Local;

	public LiveInput Poll(DateTime? localOverride, int targetSamples)
	{
		Rhino.Display.RhinoView view = _doc.Views.ActiveView;
		if (view == null)
		{
			return null;
		}
		System.Drawing.Size size = view.ActiveViewport.Size;
		double aspect = size.Height > 0 ? (double)size.Width / size.Height : 16.0 / 9.0;
		if (_cs == null || (_dirty && (DateTime.UtcNow - _lastChange).TotalMilliseconds > 500.0))
		{
			List<RhinoObject> objs = RenderActions.Targets(_doc);
			if (objs.Count == 0)
			{
				return null;
			}
			RenderOptions live = Live(_o);
			QualityPlan plan = RenderSetup.PlanOf(live, aspect);
			CollectedScene cs = RhinoRenderScene.Collect(_doc, objs, live, _place, plan);
			if (cs.Objects == 0 || cs.Scene.Instances.Count == 0)
			{
				return null;
			}
			_cs = cs;
			_plan = plan;
			_revision++;
			_dirty = false;
		}
		double a;
		RenderCamera cam = RhinoRenderScene.CameraOf(view.ActiveViewport, _cs, out a);
		cam.LensRadius = _o.LensRadiusM;
		RenderScene scene = _cs.Scene.ShallowCopy();
		scene.Camera = cam;
		scene.ExposureEv = _o.ExposureEv;
		PlaceRequest place = _place.Clone();
		if (localOverride.HasValue)
		{
			place.Local = localOverride.Value;
		}
		SunPlacing.Apply(scene, place);
		QualityPlan p = _plan.Clone();
		p.Samples = targetSamples;
		p.Height = Math.Max(16, (int)Math.Round(p.Width / Math.Max(0.1, a)));
		return new LiveInput { Scene = scene, Plan = p, Revision = _revision };
	}

	/// <summary>The live picture is small so that it answers quickly: at most 960 pixels wide, the draft texture size.</summary>
	private static RenderOptions Live(RenderOptions o)
	{
		RenderOptions c = (RenderOptions)o.GetType().GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(o, null);
		c.ImageWidth = Math.Min(960, Math.Max(320, o.ImageWidth));
		c.ImageHeight = 0;
		c.Quality = RenderQuality.Draft;
		return c;
	}

	public string Save(byte[] srgb8, int width, int height)
	{
		string folder = RenderActions.OutputFolder(_doc, _o);
		Directory.CreateDirectory(folder);
		string path = RenderOutput.Unique(folder, RenderOutput.FileName("live", _place, ".png"));
		File.WriteAllBytes(path, Terra.Materials.Png.Encode(srgb8, width, height, 3, new[] { new System.Collections.Generic.KeyValuePair<string, string>("Software", "Terrain Builder live render") }));
		return path;
	}
}

/// <summary>Opens the live window beside Rhino.</summary>
internal static class LiveRender
{
	public static Result Open(RhinoDoc doc, RenderOptions o, PlaceRequest place)
	{
		if (doc.Views.ActiveView == null)
		{
			RhinoApp.WriteLine(Loc.T("live.noview"));
			return Result.Failure;
		}
		LiveRenderHost host = new LiveRenderHost(doc, o, place);
		LiveRenderWindow window = new LiveRenderWindow(host);
		window.Owner = Rhino.UI.RhinoEtoApp.MainWindow;
		window.Closed += delegate
		{
			host.Dispose();
			if (window.Result == LiveResult.Back)
			{
				RhinoApp.InvokeOnUiThread(new Action(delegate { RhinoApp.RunScript("_TerrainRenderImage", false); }));
			}
		};
		window.Show();
		RhinoApp.WriteLine(Loc.T("live.opened"));
		return Result.Success;
	}
}
