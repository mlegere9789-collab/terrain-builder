using System;

namespace Terra.Core;

/// <summary>
/// How big a preview picture may be inside a dialog window. A picture of a fixed size (340 x 440) pushes the controls under it, and the buttons below them, out of a
/// small window (a 1366 x 768 screen at 150 % text scale leaves about 910 x 512 logical pixels, so a dialog of about 819 x 460). The picture shrinks with the window,
/// keeps its proportions, and never grows past its natural size.
/// </summary>
public static class PictureFit
{
	/// <summary>The natural size of the figure preview.</summary>
	public const int FullWidth = 340;

	public const int FullHeight = 440;

	/// <summary>The smallest height the picture is shrunk to; below it the column scrolls instead.</summary>
	public const int MinHeight = 160;

	/// <summary>Height taken by the title row, the button row, the padding and the spacing around the body of the dialog.</summary>
	public const int FrameHeight = 110;

	/// <summary>Height of what sits under the picture in the same column: the view buttons, the turn label and slider, the summary and the note.</summary>
	public const int UnderPictureHeight = 170;

	/// <summary>The share of the window width the picture column may take.</summary>
	public const double MaxWidthShare = 0.4;

	/// <summary>The picture size for a dialog of the given client size, with the natural aspect ratio.</summary>
	public static void Size(int windowWidth, int windowHeight, out int width, out int height)
	{
		int byHeight = windowHeight - FrameHeight - UnderPictureHeight;
		int byWidth = (int)Math.Floor(windowWidth * MaxWidthShare * FullHeight / (double)FullWidth);
		int h = Math.Max(MinHeight, Math.Min(FullHeight, Math.Min(byHeight, byWidth)));
		height = h;
		width = (int)Math.Round(h * FullWidth / (double)FullHeight);
	}
}
