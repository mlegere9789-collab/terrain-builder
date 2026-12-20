using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using Rhino;
using Rhino.Display;
using Terra.Core;
using Terra.Sun;

namespace Terra.RhinoSun;

/// <summary>How a picture of a series is made.</summary>
public enum SeriesCapture
{
	/// <summary>The renderer of the document: the Render command, then the render window is saved.</summary>
	Render,
	/// <summary>The active viewport as it looks (for example in Rendered display mode), captured at the requested size.</summary>
	Viewport,
}

/// <summary>Makes one picture of the current document with its current sun and saves it as a PNG (compile-only shell; the plan and the file names come from LightSeries).</summary>
public static class RhinoSunSeries
{
	/// <summary>Renders or captures and saves. Returns true when the file exists afterwards. The Render capture falls back to the viewport capture when the render window could not be saved.</summary>
	public static bool MakePicture(RhinoDoc doc, string path, int width, int height, SeriesCapture capture, out SeriesCapture used)
	{
		return MakePicture(doc, path, width, height, capture, out used, out _);
	}

	/// <summary>
	/// <paramref name="renderNeedsScriptRunner"/> is true when a render was asked for but this command is not a script runner: RhinoCommon documents that RunScript
	/// runs to completion only there, so the picture is the viewport instead of a file that might not exist yet (AUD-2 M-3).
	/// </summary>
	public static bool MakePicture(RhinoDoc doc, string path, int width, int height, SeriesCapture capture, out SeriesCapture used, out bool renderNeedsScriptRunner)
	{
		used = capture;
		renderNeedsScriptRunner = false;
		if (capture == SeriesCapture.Render && !DeferredScripts.RenderIsSafe(true, Rhino.Commands.Command.InScriptRunnerCommand()))
		{
			renderNeedsScriptRunner = true;
			used = SeriesCapture.Viewport;
		}
		else if (capture == SeriesCapture.Render)
		{
			Rhino.Render.RenderSettings rs = doc.RenderSettings;
			Size oldSize = rs.ImageSize;
			bool oldUseViewport = rs.UseViewportSize;
			try
			{
				if (File.Exists(path))
				{
					File.Delete(path);
				}
				rs.ImageSize = new Size(width, height);
				rs.UseViewportSize = false;
				doc.RenderSettings = rs;
				RhinoApp.RunScript("_-Render", false);
				RhinoApp.RunScript("_-SaveRenderWindowAs \"" + path + "\"", false);
				RhinoApp.RunScript("_-CloseRenderWindow", false);
			}
			catch (Exception ex) when (ex is InvalidOperationException || ex is NotSupportedException || ex is Rhino.Runtime.RdkNotLoadedException)
			{
				RhinoApp.WriteLine(ex.Message);
			}
			finally
			{
				// the document keeps the person's render size (the settings are saved in the .3dm and are not covered by undo) (AUD-2 m-6)
				Rhino.Render.RenderSettings back = doc.RenderSettings;
				back.ImageSize = oldSize;
				back.UseViewportSize = oldUseViewport;
				doc.RenderSettings = back;
			}
			if (File.Exists(path) && new FileInfo(path).Length > 0)
			{
				return true;
			}
			used = SeriesCapture.Viewport;
		}
		RhinoView view = doc.Views.ActiveView;
		if (view == null)
		{
			return false;
		}
		using (Bitmap bmp = view.CaptureToBitmap(new Size(width, height)))
		{
			if (bmp == null)
			{
				return false;
			}
			bmp.Save(path, ImageFormat.Png);
		}
		return File.Exists(path);
	}
}
