using System;
using System.Collections.Generic;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Terra.Audit;
using Terra.Core;

namespace Terra.UI;

public sealed class TileMapView : Drawable
{
	private enum Mode
	{
		None,
		Move,
		Draw,
		Handle,
		Pan
	}

	private IReadOnlyList<TileInfo> _tiles = Array.Empty<TileInfo>();

	private Aoi? _zoneDraft;

	private (double x, double y)? _lineStart;

	private Mode _mode;

	private PointF _down;

	private PointF _last;

	private Aoi? _start;

	private int _handle = -1;

	private double _vcx;

	private double _vcy;

	private double _vscale;

	private bool _viewSet;

	private readonly List<(double x, double y)> _poly = new List<(double, double)>();

	private (double x, double y) _cursor;

	private bool _space;

	private Pen _missingPen;

	private Pen _nodataPen;

	private readonly Dictionary<(int argb, float w, int dash), Pen> _pens = new Dictionary<(int, float, int), Pen>();

	private bool _hover;

	public IReadOnlyList<TileInfo> Tiles
	{
		get
		{
			return _tiles;
		}
		set
		{
			_tiles = value ?? Array.Empty<TileInfo>();
			_viewSet = false;
			SelectedTiles.RemoveAll((TileInfo t) => !_tiles.Contains(t));
		}
	}

	public Aoi? Aoi { get; set; }

	public TileInfo? SelectedTile
	{
		get
		{
			if (SelectedTiles.Count <= 0)
			{
				return null;
			}
			List<TileInfo> selectedTiles = SelectedTiles;
			return selectedTiles[selectedTiles.Count - 1];
		}
	}

	public List<TileInfo> SelectedTiles { get; } = new List<TileInfo>();


	public AoiShape DrawShape { get; set; }

	public Action<Aoi>? AoiChanged { get; set; }

	public Action<string>? Inspect { get; set; }

	public Action<TileInfo>? TileSelected { get; set; }

	public IReadOnlyList<DetailZone> Zones { get; set; } = Array.Empty<DetailZone>();


	public bool ZoneMode { get; set; }

	public Action<Aoi>? ZoneDrawn { get; set; }

	public bool LineMode { get; set; }

	public Action<double, double, double, double>? LineDrawn { get; set; }

	public bool HasData => Tiles.Any((TileInfo t) => t.LoadError == null);

	private double Step => Tiles.FirstOrDefault((TileInfo t) => t.LoadError == null)?.Grid.Step ?? 0.5;

	public bool HasSources { get; set; }

	private static Color C(int argb)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		return Color.FromArgb(argb);
	}

	public TileMapView()
	{
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		((Drawable)this).CanFocus = true;
		((Panel)this).MinimumSize = new Size(360, 260);
	}

	private (double x0, double x1, double y0, double y1) ContentBounds()
	{
		DataRect dataRect = AreaFit.ViewBounds(Tiles, Aoi);
		double x = dataRect.X0;
		double num = dataRect.X1;
		double y = dataRect.Y0;
		double num2 = dataRect.Y1;
		if (num <= x)
		{
			num = x + 1.0;
		}
		if (num2 <= y)
		{
			num2 = y + 1.0;
		}
		return (x0: x, x1: num, y0: y, y1: num2);
	}

	public Aoi? WholeData()
	{
		return AreaFit.DefaultArea(Tiles, SelectedTile);
	}

	public void FitView()
	{
		(double x0, double x1, double y0, double y1) tuple = ContentBounds();
		double item = tuple.x0;
		double item2 = tuple.x1;
		double item3 = tuple.y0;
		double item4 = tuple.y1;
		_vcx = (item + item2) / 2.0;
		_vcy = (item3 + item4) / 2.0;
		_vscale = Math.Min((double)Math.Max(1, ((Control)this).Width - 20) / (item2 - item), (double)Math.Max(1, ((Control)this).Height - 20) / (item4 - item3));
		_viewSet = true;
		((Control)this).Invalidate();
	}

	private void EnsureView()
	{
		if (!_viewSet)
		{
			FitView();
		}
	}

	private float Sx(double x)
	{
		return (float)((double)((Control)this).Width / 2.0 + (x - _vcx) * _vscale);
	}

	private float Sy(double y)
	{
		return (float)((double)((Control)this).Height / 2.0 - (y - _vcy) * _vscale);
	}

	private double Wx(float px)
	{
		return _vcx + ((double)px - (double)((Control)this).Width / 2.0) / _vscale;
	}

	private double Wy(float py)
	{
		return _vcy - ((double)py - (double)((Control)this).Height / 2.0) / _vscale;
	}

	private GridInfo? FirstGrid()
	{
		foreach (TileInfo tile in Tiles)
		{
			if (tile.LoadError == null)
			{
				return tile.Grid;
			}
		}
		return null;
	}

	private double SnapX(double x)
	{
		GridInfo? gridInfo = FirstGrid();
		if (gridInfo.HasValue)
		{
			GridInfo valueOrDefault = gridInfo.GetValueOrDefault();
			return valueOrDefault.X0 + Math.Round((x - valueOrDefault.X0) / valueOrDefault.Step) * valueOrDefault.Step;
		}
		return x;
	}

	private double SnapY(double y)
	{
		GridInfo? gridInfo = FirstGrid();
		if (gridInfo.HasValue)
		{
			GridInfo valueOrDefault = gridInfo.GetValueOrDefault();
			return valueOrDefault.Y0 + Math.Round((y - valueOrDefault.Y0) / valueOrDefault.Step) * valueOrDefault.Step;
		}
		return y;
	}

	private Pen PenOf(Color c, float width, DashStyle? dash = null)
	{
		//IL_004c: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Expected O, but got Unknown
		(int, float, int) key = (((Color)(ref c)).ToArgb(), width, (!(dash == (DashStyle)null)) ? ((dash == DashStyles.Dot) ? 1 : ((dash == DashStyles.Dash) ? 2 : 3)) : 0);
		if (!_pens.TryGetValue(key, out Pen value))
		{
			value = new Pen(c, width);
			if (dash != (DashStyle)null)
			{
				value.DashStyle = dash;
			}
			_pens[key] = value;
		}
		return value;
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			foreach (Pen value in _pens.Values)
			{
				value.Dispose();
			}
			_pens.Clear();
		}
		((Control)this).Dispose(disposing);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_0052: Unknown result type (might be due to invalid IL or missing references)
		//IL_0380: Unknown result type (might be due to invalid IL or missing references)
		//IL_0385: Unknown result type (might be due to invalid IL or missing references)
		//IL_038c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0391: Unknown result type (might be due to invalid IL or missing references)
		//IL_0640: Unknown result type (might be due to invalid IL or missing references)
		//IL_048b: Unknown result type (might be due to invalid IL or missing references)
		//IL_04b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0595: Unknown result type (might be due to invalid IL or missing references)
		//IL_055c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0256: Unknown result type (might be due to invalid IL or missing references)
		//IL_0284: Unknown result type (might be due to invalid IL or missing references)
		//IL_07a7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0703: Unknown result type (might be due to invalid IL or missing references)
		//IL_0848: Unknown result type (might be due to invalid IL or missing references)
		//IL_08d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_0997: Unknown result type (might be due to invalid IL or missing references)
		//IL_08eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_08f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_09d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_092e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0933: Unknown result type (might be due to invalid IL or missing references)
		//IL_093b: Unknown result type (might be due to invalid IL or missing references)
		((Drawable)this).OnPaint(e);
		EnsureView();
		_missingPen = PenOf(C(Accessibility.Palette.MissingHatch), 1f);
		_nodataPen = PenOf(C(Accessibility.Palette.NodataOutline), 1f);
		Graphics graphics = e.Graphics;
		graphics.Clear(C(Accessibility.Palette.MapBackground));
		List<TileInfo> list = Tiles.Where((TileInfo t) => t.LoadError == null).ToList();
		Font val = SystemFonts.Default((float?)Accessibility.Scaled(8f), (FontDecoration)0);
		List<TileInfo> list2 = list.Where((TileInfo t) => t.NameInfo != null).ToList();
		if (list2.Count > 0 && list2.Count == list.Count)
		{
			int num = list2.Min((TileInfo t) => t.NameInfo.XKm);
			int num2 = list2.Max((TileInfo t) => t.NameInfo.XKm);
			int num3 = list2.Min((TileInfo t) => t.NameInfo.YKm);
			int num4 = list2.Max((TileInfo t) => t.NameInfo.YKm);
			if ((num2 - num + 1) * (num4 - num3 + 1) <= 1600)
			{
				HashSet<(int, int)> hashSet = new HashSet<(int, int)>(list2.Select((TileInfo t) => (XKm: t.NameInfo.XKm, YKm: t.NameInfo.YKm)));
				for (int i = num; i <= num2; i++)
				{
					for (int j = num3; j <= num4; j++)
					{
						if (!hashSet.Contains((i, j)))
						{
							float num5 = Sx((double)i * 1000.0);
							float num6 = Sy((double)j * 1000.0);
							float num7 = Sx((double)(i + 1) * 1000.0) - num5;
							float num8 = Sy((double)(j - 1) * 1000.0) - num6;
							graphics.FillRectangle(C(Accessibility.Palette.MissingFill), num5, num6, num7, num8);
							Hatch(graphics, _missingPen, num5, num6, num7, num8);
							graphics.DrawText(val, C(Accessibility.Palette.MapText), num5 + 3f, num6 + 3f, $"{i}_{j} " + Loc.T("tile.missing"));
						}
					}
				}
			}
		}
		double num9 = ((list.Count > 0) ? ((IEnumerable<TileInfo>)list).Min((Func<TileInfo, double>)((TileInfo t) => t.Stats.Min)) : 0.0);
		double num10 = ((list.Count > 0) ? ((IEnumerable<TileInfo>)list).Max((Func<TileInfo, double>)((TileInfo t) => t.Stats.Max)) : 1.0);
		Color val2 = C(Accessibility.Palette.TileFillLow);
		Color val3 = C(Accessibility.Palette.TileFillHigh);
		foreach (TileInfo item in list)
		{
			GridInfo grid = item.Grid;
			float num11 = Sx(grid.X0);
			float num12 = Sy(grid.Y0);
			float num13 = Sx(grid.X(grid.Cols - 1)) - num11;
			float num14 = Sy(grid.Y(grid.Rows - 1)) - num12;
			double num15 = ((num10 > num9) ? ((item.Stats.Mean - num9) / (num10 - num9)) : 0.0);
			graphics.FillRectangle(Color.FromArgb((int)((double)((Color)(ref val2)).Rb + (double)(((Color)(ref val3)).Rb - ((Color)(ref val2)).Rb) * num15), (int)((double)((Color)(ref val2)).Gb + (double)(((Color)(ref val3)).Gb - ((Color)(ref val2)).Gb) * num15), (int)((double)((Color)(ref val2)).Bb + (double)(((Color)(ref val3)).Bb - ((Color)(ref val2)).Bb) * num15), 255), num11, num12, num13, num14);
			bool flag = SelectedTiles.Contains(item);
			graphics.DrawRectangle(PenOf(C(Accessibility.Palette.TileOutline), (!flag) ? 1 : 3), num11, num12, num13, num14);
			(int, int, int, int)? nodataBox = item.Stats.NodataBox;
			if (nodataBox.HasValue)
			{
				(int, int, int, int) valueOrDefault = nodataBox.GetValueOrDefault();
				float num16 = Sx(grid.X(valueOrDefault.Item1));
				float num17 = Sy(grid.Y(valueOrDefault.Item2));
				float num18 = Sx(grid.X(valueOrDefault.Item3)) - num16;
				float num19 = Sy(grid.Y(valueOrDefault.Item4)) - num17;
				graphics.DrawRectangle(PenOf(C(Accessibility.Palette.NodataOutline), 2f), num16, num17, num18, num19);
				Hatch(graphics, _nodataPen, num16, num17, num18, num19);
			}
			graphics.DrawText(val, C(Accessibility.Palette.MapText), num11 + 3f, num12 + 3f, (flag ? "[x] " : "") + ((item.NameInfo != null) ? $"{item.NameInfo.XKm}_{item.NameInfo.YKm}" : item.Name));
		}
		Pen pen = PenOf(C(Accessibility.Palette.Teal), 2f, DashStyles.Dot);
		using (IEnumerator<DetailZone> enumerator2 = Zones.GetEnumerator())
		{
			DetailZone current2;
			Aoi aoi;
			Aoi a;
			for (; enumerator2.MoveNext(); a = aoi, DrawAoi(graphics, a, pen), graphics.DrawText(val, C(Accessibility.Palette.Teal), Sx(current2.XMin) + 3f, Sy(current2.YMax) + 3f, $"{current2.Name} e={current2.MaxError:0.###}"))
			{
				current2 = enumerator2.Current;
				switch (current2.Shape)
				{
				case AoiShape.Circle:
					aoi = Terra.Core.Aoi.Circle(current2.CenterX, current2.CenterY, current2.Radius);
					continue;
				case AoiShape.Polygon:
					if (current2.PolygonXY != null)
					{
						aoi = Terra.Core.Aoi.Polygon(current2.PolygonXY);
						continue;
					}
					break;
				}
				aoi = Terra.Core.Aoi.Rect(current2.XMin, current2.YMin, current2.XMax, current2.YMax);
			}
		}
		if (_zoneDraft != null)
		{
			DrawAoi(graphics, _zoneDraft, pen);
		}
		Pen val4 = PenOf(C(Accessibility.Palette.AoiOutline), 2f, DashStyles.Dash);
		if (Aoi != null)
		{
			DrawAoi(graphics, Aoi, val4);
			DrawHandles(graphics, Aoi);
		}
		(double, double)? lineStart = _lineStart;
		if (lineStart.HasValue)
		{
			(double, double) valueOrDefault2 = lineStart.GetValueOrDefault();
			graphics.DrawLine(val4, Sx(valueOrDefault2.Item1), Sy(valueOrDefault2.Item2), Sx(_cursor.x), Sy(_cursor.y));
			graphics.FillRectangle(C(Accessibility.Palette.AoiOutline), Sx(valueOrDefault2.Item1) - 3f, Sy(valueOrDefault2.Item2) - 3f, 6f, 6f);
		}
		if (_poly.Count > 0)
		{
			List<PointF> list3 = ((IEnumerable<(double, double)>)_poly).Select((Func<(double, double), PointF>)(((double x, double y) p) => new PointF(Sx(p.x), Sy(p.y)))).ToList();
			list3.Add(new PointF(Sx(_cursor.x), Sy(_cursor.y)));
			for (int k = 0; k + 1 < list3.Count; k++)
			{
				graphics.DrawLine(val4, list3[k], list3[k + 1]);
			}
			foreach (PointF item2 in list3.Take(list3.Count - 1))
			{
				PointF current3 = item2;
				graphics.FillRectangle(C(Accessibility.Palette.AoiOutline), ((PointF)(ref current3)).X - 3f, ((PointF)(ref current3)).Y - 3f, 6f, 6f);
			}
		}
		else if (_mode == Mode.Draw)
		{
			_ = _start;
		}
		graphics.DrawText(val, C(Accessibility.Palette.HintText), 6f, (float)(((Control)this).Height - 18), Loc.T((DrawShape == AoiShape.Polygon) ? "tile.click.poly" : "tile.click"));
		graphics.DrawText(val, C(Accessibility.Palette.HintText), 6f, 4f, _hover ? MapText.Cursor(_cursor.x, _cursor.y) : (Loc.T("map.centre") + " " + MapText.Cursor(_vcx, _vcy)));
		DrawOverlayMessage(graphics, val, list.Count > 0);
	}

	private void DrawOverlayMessage(Graphics g, Font font, bool hasTiles)
	{
		//IL_0106: Unknown result type (might be due to invalid IL or missing references)
		//IL_010b: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0196: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0204: Unknown result type (might be due to invalid IL or missing references)
		//IL_0209: Unknown result type (might be due to invalid IL or missing references)
		Graphics g2 = g;
		string text = MapText.OverlayKey(HasSources, hasTiles, Aoi != null);
		if (text == null)
		{
			return;
		}
		Font big = SystemFonts.Bold((float?)Accessibility.Scaled(11f), (FontDecoration)0);
		string text2 = Loc.T(text);
		float num = Math.Max(80, ((Control)this).Width - 40);
		List<string> list = new List<string>();
		string text3 = "";
		string[] array = text2.Split(' ');
		SizeF val;
		foreach (string text4 in array)
		{
			string text5 = ((text3.Length == 0) ? text4 : (text3 + " " + text4));
			if (text3.Length > 0)
			{
				val = g2.MeasureString(big, text5);
				if (((SizeF)(ref val)).Width > num)
				{
					list.Add(text3);
					text3 = text4;
					continue;
				}
			}
			text3 = text5;
		}
		if (text3.Length > 0)
		{
			list.Add(text3);
		}
		val = g2.MeasureString(big, "Ag");
		float num2 = ((SizeF)(ref val)).Height + 2f;
		float num3 = list.Max(delegate(string l)
		{
			//IL_000d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0012: Unknown result type (might be due to invalid IL or missing references)
			SizeF val3 = g2.MeasureString(big, l);
			return ((SizeF)(ref val3)).Width;
		}) + 24f;
		float num4 = (float)list.Count * num2 + 16f;
		float num5 = ((float)((Control)this).Width - num3) / 2f;
		float num6 = (hasTiles ? Math.Max(24f, (float)((Control)this).Height - num4 - 40f) : (((float)((Control)this).Height - num4) / 2f));
		g2.FillRectangle(C(Accessibility.Palette.PanelBackground), num5, num6, num3, num4);
		g2.DrawRectangle(PenOf(C(Accessibility.Palette.TileOutline), 1f), num5, num6, num3, num4);
		for (int j = 0; j < list.Count; j++)
		{
			Graphics obj = g2;
			Font obj2 = big;
			Color val2 = C(Accessibility.Palette.MapText);
			val = g2.MeasureString(big, list[j]);
			obj.DrawText(obj2, val2, num5 + (num3 - ((SizeF)(ref val)).Width) / 2f, num6 + 8f + (float)j * num2, list[j]);
		}
	}

	private void Hatch(Graphics g, Pen pen, float x, float y, float w, float h)
	{
		//IL_0087: Unknown result type (might be due to invalid IL or missing references)
		if (w < 2f || h < 2f)
		{
			return;
		}
		float num = Math.Max(x, 0f);
		float num2 = Math.Max(y, 0f);
		float num3 = Math.Min(x + w, ((Control)this).Width);
		float num4 = Math.Min(y + h, ((Control)this).Height);
		if (!(num3 <= num) && !(num4 <= num2))
		{
			float num5 = Math.Max(0f, num + num2 - x - y);
			float num6 = Math.Min(w + h, num3 + num4 - x - y);
			g.SetClip(new RectangleF(num, num2, num3 - num, num4 - num2));
			for (float num7 = (float)Math.Floor(num5 / 6f) * 6f; num7 <= num6; num7 += 6f)
			{
				g.DrawLine(pen, x + Math.Min(num7, w), y + Math.Max(0f, num7 - w), x + Math.Max(0f, num7 - h), y + Math.Min(num7, h));
			}
			g.ResetClip();
		}
	}

	private void DrawAoi(Graphics g, Aoi a, Pen pen)
	{
		switch (a.Shape)
		{
		case AoiShape.Circle:
			g.DrawEllipse(pen, Sx(a.XMin), Sy(a.YMax), Sx(a.XMax) - Sx(a.XMin), Sy(a.YMin) - Sy(a.YMax));
			return;
		case AoiShape.Polygon:
		{
			double[] polygonXY = a.PolygonXY;
			if (polygonXY != null && polygonXY.Length >= 6)
			{
				for (int i = 0; i < polygonXY.Length / 2; i++)
				{
					int num = (i + 1) % (polygonXY.Length / 2);
					g.DrawLine(pen, Sx(polygonXY[2 * i]), Sy(polygonXY[2 * i + 1]), Sx(polygonXY[2 * num]), Sy(polygonXY[2 * num + 1]));
				}
				return;
			}
			break;
		}
		}
		g.DrawRectangle(pen, Sx(a.XMin), Sy(a.YMax), Sx(a.XMax) - Sx(a.XMin), Sy(a.YMin) - Sy(a.YMax));
	}

	private IEnumerable<(double x, double y)> HandlePoints(Aoi a)
	{
		switch (a.Shape)
		{
		case AoiShape.Polygon:
		{
			double[] p = a.PolygonXY;
			if (p != null)
			{
				for (int i = 0; i + 1 < p.Length; i += 2)
				{
					yield return (x: p[i], y: p[i + 1]);
				}
				yield break;
			}
			break;
		}
		case AoiShape.Circle:
			yield return (x: a.CenterX + a.Radius, y: a.CenterY);
			yield return (x: a.CenterX, y: a.CenterY + a.Radius);
			yield return (x: a.CenterX - a.Radius, y: a.CenterY);
			yield return (x: a.CenterX, y: a.CenterY - a.Radius);
			yield break;
		}
		double mx = (a.XMin + a.XMax) / 2.0;
		double my = (a.YMin + a.YMax) / 2.0;
		yield return (x: a.XMin, y: a.YMin);
		yield return (x: mx, y: a.YMin);
		yield return (x: a.XMax, y: a.YMin);
		yield return (x: a.XMax, y: my);
		yield return (x: a.XMax, y: a.YMax);
		yield return (x: mx, y: a.YMax);
		yield return (x: a.XMin, y: a.YMax);
		yield return (x: a.XMin, y: my);
	}

	private void DrawHandles(Graphics g, Aoi a)
	{
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		foreach (var (x, y) in HandlePoints(a))
		{
			g.FillRectangle(C(Accessibility.Palette.MapBackground), Sx(x) - 4f, Sy(y) - 4f, 8f, 8f);
			g.DrawRectangle(PenOf(C(Accessibility.Palette.AoiOutline), 2f), Sx(x) - 4f, Sy(y) - 4f, 8f, 8f);
		}
	}

	private int HitHandle(Aoi a, PointF p)
	{
		int num = 0;
		foreach (var (x, y) in HandlePoints(a))
		{
			if (Math.Abs(Sx(x) - ((PointF)(ref p)).X) <= 6f && Math.Abs(Sy(y) - ((PointF)(ref p)).Y) <= 6f)
			{
				return num;
			}
			num++;
		}
		return -1;
	}

	private static Aoi Moved(Aoi a, double dx, double dy)
	{
		switch (a.Shape)
		{
		case AoiShape.Circle:
			return Terra.Core.Aoi.Circle(a.CenterX + dx, a.CenterY + dy, a.Radius, a.Name);
		case AoiShape.Polygon:
			if (a.PolygonXY != null)
			{
				return Terra.Core.Aoi.Polygon(a.PolygonXY.Select((double v, int i) => v + ((i % 2 == 0) ? dx : dy)).ToArray(), a.Name);
			}
			break;
		}
		return Terra.Core.Aoi.Rect(a.XMin + dx, a.YMin + dy, a.XMax + dx, a.YMax + dy, a.Name);
	}

	private Aoi Resized(Aoi a, int h, double x, double y)
	{
		switch (a.Shape)
		{
		case AoiShape.Polygon:
			if (a.PolygonXY != null)
			{
				double[] array = (double[])a.PolygonXY.Clone();
				if (h >= 0 && 2 * h + 1 < array.Length)
				{
					array[2 * h] = x;
					array[2 * h + 1] = y;
				}
				return Terra.Core.Aoi.Polygon(array, a.Name);
			}
			break;
		case AoiShape.Circle:
		{
			double r = Math.Max(Step, Math.Round(Math.Sqrt((x - a.CenterX) * (x - a.CenterX) + (y - a.CenterY) * (y - a.CenterY)) / Step) * Step);
			return Terra.Core.Aoi.Circle(a.CenterX, a.CenterY, r, a.Name);
		}
		}
		double num = a.XMin;
		double num2 = a.XMax;
		double num3 = a.YMin;
		double num4 = a.YMax;
		if ((h == 0 || (uint)(h - 6) <= 1u) ? true : false)
		{
			num = x;
		}
		if ((uint)(h - 2) <= 2u)
		{
			num2 = x;
		}
		if ((uint)h <= 2u)
		{
			num3 = y;
		}
		if ((uint)(h - 4) <= 2u)
		{
			num4 = y;
		}
		if (num2 - num < Step)
		{
			if ((h == 0 || (uint)(h - 6) <= 1u) ? true : false)
			{
				num = num2 - Step;
			}
			else
			{
				num2 = num + Step;
			}
		}
		if (num4 - num3 < Step)
		{
			if ((uint)h <= 2u)
			{
				num3 = num4 - Step;
			}
			else
			{
				num4 = num3 + Step;
			}
		}
		return Terra.Core.Aoi.Rect(num, num3, num2, num4, a.Name);
	}

	private Aoi? Drawn(double ax, double ay, double bx, double by)
	{
		if (DrawShape == AoiShape.Circle)
		{
			double num = Math.Round(Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)) / Step) * Step;
			if (!(num >= Step))
			{
				return null;
			}
			return Terra.Core.Aoi.Circle(ax, ay, num);
		}
		double num2 = Math.Min(ax, bx);
		double num3 = Math.Max(ax, bx);
		double num4 = Math.Min(ay, by);
		double num5 = Math.Max(ay, by);
		if (!(num3 - num2 >= Step) || !(num5 - num4 >= Step))
		{
			return null;
		}
		return Terra.Core.Aoi.Rect(num2, num4, num3, num5);
	}

	private bool Inside(Aoi a, PointF p)
	{
		return a.Contains(Wx(((PointF)(ref p)).X), Wy(((PointF)(ref p)).Y));
	}

	private void ClosePolygon()
	{
		if (_poly.Count >= 3)
		{
			Aoi aoi = null;
			try
			{
				aoi = Terra.Core.Aoi.Polygon(_poly.SelectMany(((double x, double y) p) => new double[2] { p.x, p.y }).ToArray());
			}
			catch (Exception ex) when (((ex is TerraException || ex is ArgumentException) ? 1 : 0) != 0)
			{
				Inspect?.Invoke((ex is TerraException ex2) ? ex2.Msg.ToString() : ex.Message);
			}
			_poly.Clear();
			if (aoi != null)
			{
				if (ZoneMode)
				{
					ZoneDrawn?.Invoke(aoi);
				}
				else
				{
					Aoi = aoi;
					AoiChanged?.Invoke(aoi);
				}
			}
		}
		else
		{
			_poly.Clear();
		}
		((Control)this).Invalidate();
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_0092: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_00aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0101: Unknown result type (might be due to invalid IL or missing references)
		//IL_0106: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0204: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0228: Unknown result type (might be due to invalid IL or missing references)
		//IL_022e: Invalid comparison between Unknown and I4
		//IL_02f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_024d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0262: Unknown result type (might be due to invalid IL or missing references)
		((Control)this).OnMouseDown(e);
		((Control)this).Focus();
		EnsureView();
		PointF val = (_down = (_last = e.Location));
		if (!HasData && !((Enum)e.Buttons).HasFlag((Enum)(object)(MouseButtons)2) && !((Enum)e.Buttons).HasFlag((Enum)(object)(MouseButtons)4))
		{
			_mode = Mode.None;
			Inspect?.Invoke(Loc.T(HasSources ? "map.audit" : "map.empty"));
		}
		else if (((Enum)e.Buttons).HasFlag((Enum)(object)(MouseButtons)2) || ((Enum)e.Buttons).HasFlag((Enum)(object)(MouseButtons)4) || _space)
		{
			_mode = Mode.Pan;
		}
		else
		{
			if (!((Enum)e.Buttons).HasFlag((Enum)(object)(MouseButtons)1))
			{
				return;
			}
			val = e.Location;
			double num = Wx(((PointF)(ref val)).X);
			val = e.Location;
			double num2 = Wy(((PointF)(ref val)).Y);
			if (LineMode)
			{
				double num3 = SnapX(num);
				double num4 = SnapY(num2);
				_mode = Mode.None;
				(double, double)? lineStart = _lineStart;
				if (lineStart.HasValue)
				{
					(double, double) valueOrDefault = lineStart.GetValueOrDefault();
					_lineStart = null;
					if (Math.Abs(num3 - valueOrDefault.Item1) + Math.Abs(num4 - valueOrDefault.Item2) > 0.0)
					{
						LineDrawn?.Invoke(valueOrDefault.Item1, valueOrDefault.Item2, num3, num4);
					}
				}
				else
				{
					_lineStart = (num3, num4);
				}
				((Control)this).Invalidate();
				return;
			}
			if (((Enum)e.Modifiers).HasFlag((Enum)(object)(Keys)16384))
			{
				_mode = Mode.None;
				SelectTileAt(num, num2, toggle: true);
				return;
			}
			if (DrawShape == AoiShape.Polygon && !((Enum)e.Modifiers).HasFlag((Enum)(object)(Keys)4096) && (ZoneMode || (int)e.Buttons != 1 || _poly.Count != 0 || Aoi == null || (HitHandle(Aoi, e.Location) < 0 && !Inside(Aoi, e.Location))))
			{
				_poly.Add((SnapX(num), SnapY(num2)));
				_mode = Mode.None;
				((Control)this).Invalidate();
				return;
			}
			_start = Aoi;
			if (ZoneMode)
			{
				_mode = Mode.Draw;
				return;
			}
			if (Aoi != null)
			{
				int num5 = HitHandle(Aoi, e.Location);
				if (num5 >= 0)
				{
					_mode = Mode.Handle;
					_handle = num5;
					return;
				}
			}
			if (Aoi != null && Inside(Aoi, e.Location))
			{
				_mode = Mode.Move;
			}
			else
			{
				_mode = Mode.Draw;
			}
		}
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		//IL_0063: Unknown result type (might be due to invalid IL or missing references)
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		//IL_007d: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_008f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0094: Unknown result type (might be due to invalid IL or missing references)
		//IL_0131: Unknown result type (might be due to invalid IL or missing references)
		//IL_0136: Unknown result type (might be due to invalid IL or missing references)
		//IL_0146: Unknown result type (might be due to invalid IL or missing references)
		//IL_014b: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0181: Unknown result type (might be due to invalid IL or missing references)
		//IL_0186: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_01de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_010a: Unknown result type (might be due to invalid IL or missing references)
		((Control)this).OnMouseMove(e);
		EnsureView();
		PointF location = e.Location;
		double item = SnapX(Wx(((PointF)(ref location)).X));
		location = e.Location;
		_cursor = (x: item, y: SnapY(Wy(((PointF)(ref location)).Y)));
		location = e.Location;
		int hover;
		if (((PointF)(ref location)).X >= 0f)
		{
			location = e.Location;
			if (((PointF)(ref location)).Y >= 0f)
			{
				location = e.Location;
				if (((PointF)(ref location)).X <= (float)((Control)this).Width)
				{
					location = e.Location;
					hover = ((((PointF)(ref location)).Y <= (float)((Control)this).Height) ? 1 : 0);
					goto IL_00ab;
				}
			}
		}
		hover = 0;
		goto IL_00ab;
		IL_00ab:
		_hover = (byte)hover != 0;
		((Control)this).Invalidate();
		if (_mode != 0 && (int)e.Buttons == 0)
		{
			EndDrag(e.Location, commit: true);
			return;
		}
		if (_mode == Mode.None)
		{
			((Control)this).Cursor = ((Aoi != null && HitHandle(Aoi, e.Location) >= 0) ? Cursors.Crosshair : ((Aoi != null && Inside(Aoi, e.Location)) ? Cursors.Move : Cursors.Default));
			return;
		}
		location = e.Location;
		double num = Wx(((PointF)(ref location)).X);
		location = e.Location;
		double num2 = Wy(((PointF)(ref location)).Y);
		switch (_mode)
		{
		case Mode.Pan:
		{
			double vcx = _vcx;
			location = e.Location;
			_vcx = vcx - (double)(((PointF)(ref location)).X - ((PointF)(ref _last)).X) / _vscale;
			double vcy = _vcy;
			location = e.Location;
			_vcy = vcy + (double)(((PointF)(ref location)).Y - ((PointF)(ref _last)).Y) / _vscale;
			_last = e.Location;
			((Control)this).Invalidate();
			break;
		}
		case Mode.Move:
			if (_start != null)
			{
				double dx = Math.Round((num - Wx(((PointF)(ref _down)).X)) / Step) * Step;
				double dy = Math.Round((num2 - Wy(((PointF)(ref _down)).Y)) / Step) * Step;
				Aoi = Moved(_start, dx, dy);
				((Control)this).Invalidate();
			}
			break;
		case Mode.Handle:
			if (_start != null)
			{
				Aoi = Resized(_start, _handle, SnapX(num), SnapY(num2));
				((Control)this).Invalidate();
			}
			break;
		case Mode.Draw:
		{
			Aoi aoi = Drawn(SnapX(Wx(((PointF)(ref _down)).X)), SnapY(Wy(((PointF)(ref _down)).Y)), SnapX(num), SnapY(num2));
			if (aoi != null)
			{
				if (ZoneMode)
				{
					_zoneDraft = aoi;
				}
				else
				{
					Aoi = aoi;
				}
				((Control)this).Invalidate();
			}
			break;
		}
		}
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		//IL_0009: Unknown result type (might be due to invalid IL or missing references)
		((Control)this).OnMouseUp(e);
		EndDrag(e.Location, commit: true);
	}

	protected override void OnMouseLeave(MouseEventArgs e)
	{
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		((Control)this).OnMouseLeave(e);
		_hover = false;
		((Control)this).Invalidate();
		if (_mode != 0 && (int)e.Buttons == 0)
		{
			EndDrag(e.Location, commit: true);
		}
	}

	private void EndDrag(PointF at, bool commit)
	{
		Mode mode = _mode;
		_mode = Mode.None;
		if (mode == Mode.None)
		{
			return;
		}
		bool flag = Math.Abs(((PointF)(ref at)).X - ((PointF)(ref _down)).X) > 3f || Math.Abs(((PointF)(ref at)).Y - ((PointF)(ref _down)).Y) > 3f;
		switch (mode)
		{
		case Mode.Pan:
			return;
		case Mode.Draw:
			if (ZoneMode)
			{
				Aoi zoneDraft = _zoneDraft;
				_zoneDraft = null;
				if (flag && zoneDraft != null)
				{
					ZoneDrawn?.Invoke(zoneDraft);
				}
				((Control)this).Invalidate();
				return;
			}
			break;
		}
		if (!flag)
		{
			if (_start != null || mode == Mode.Draw)
			{
				Aoi = _start;
			}
			SelectTileAt(Wx(((PointF)(ref _down)).X), Wy(((PointF)(ref _down)).Y), toggle: false);
			((Control)this).Invalidate();
		}
		else
		{
			if (commit && Aoi != null && Aoi != _start)
			{
				AoiChanged?.Invoke(Aoi);
			}
			((Control)this).Invalidate();
		}
	}

	private void SelectTileAt(double wx, double wy, bool toggle)
	{
		TileInfo tileInfo = Tiles.FirstOrDefault((TileInfo t) => t.LoadError == null && wx >= t.Grid.X0 && wx <= t.Grid.X(t.Grid.Cols - 1) && wy <= t.Grid.Y0 && wy >= t.Grid.Y(t.Grid.Rows - 1));
		if (tileInfo == null || tileInfo.Stats == null)
		{
			if (!toggle)
			{
				SelectedTiles.Clear();
			}
			((Control)this).Invalidate();
			return;
		}
		if (toggle)
		{
			if (!SelectedTiles.Remove(tileInfo))
			{
				SelectedTiles.Add(tileInfo);
			}
		}
		else
		{
			SelectedTiles.Clear();
			SelectedTiles.Add(tileInfo);
		}
		TileSelected?.Invoke(tileInfo);
		((Control)this).Invalidate();
		Inspect?.Invoke($"{tileInfo.Name}: min {tileInfo.Stats.Min:F2} max {tileInfo.Stats.Max:F2} mean {tileInfo.Stats.Mean:F2} m; nodata {tileInfo.Stats.NodataCount:N0}; SHA-256 {tileInfo.Sha256.Substring(0, 16)}...");
	}

	protected override void OnMouseDoubleClick(MouseEventArgs e)
	{
		((Control)this).OnMouseDoubleClick(e);
		if (_poly.Count <= 0)
		{
			return;
		}
		if (_poly.Count > 1)
		{
			List<(double x, double y)> poly = _poly;
			(double, double) tuple = poly[poly.Count - 1];
			List<(double x, double y)> poly2 = _poly;
			(double, double) tuple2 = poly2[poly2.Count - 2];
			if (tuple.Item1 == tuple2.Item1 && tuple.Item2 == tuple2.Item2)
			{
				_poly.RemoveAt(_poly.Count - 1);
			}
		}
		ClosePolygon();
	}

	protected override void OnMouseWheel(MouseEventArgs e)
	{
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0090: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		((Control)this).OnMouseWheel(e);
		EnsureView();
		SizeF delta = e.Delta;
		double num = ((((SizeF)(ref delta)).Height > 0f) ? 1.25 : 0.8);
		PointF location = e.Location;
		double num2 = Wx(((PointF)(ref location)).X);
		location = e.Location;
		double num3 = Wy(((PointF)(ref location)).Y);
		_vscale = Compat.Clamp(_vscale * num, 0.0001, 1000.0);
		location = e.Location;
		_vcx = num2 - ((double)((PointF)(ref location)).X - (double)((Control)this).Width / 2.0) / _vscale;
		location = e.Location;
		_vcy = num3 + ((double)((PointF)(ref location)).Y - (double)((Control)this).Height / 2.0) / _vscale;
		e.Handled = true;
		((Control)this).Invalidate();
	}

	protected override void OnSizeChanged(EventArgs e)
	{
		((Control)this).OnSizeChanged(e);
		if (!_viewSet)
		{
			((Control)this).Invalidate();
		}
	}

	protected override void OnKeyUp(KeyEventArgs e)
	{
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Invalid comparison between Unknown and I4
		((Control)this).OnKeyUp(e);
		if ((int)e.Key == 66)
		{
			_space = false;
		}
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Invalid comparison between Unknown and I4
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Invalid comparison between Unknown and I4
		//IL_0052: Unknown result type (might be due to invalid IL or missing references)
		//IL_0059: Invalid comparison between Unknown and I4
		//IL_0083: Unknown result type (might be due to invalid IL or missing references)
		//IL_008a: Invalid comparison between Unknown and I4
		//IL_00a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00af: Invalid comparison between Unknown and I4
		//IL_00c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c7: Invalid comparison between Unknown and I4
		//IL_00db: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e2: Invalid comparison between Unknown and I4
		//IL_00ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d1: Invalid comparison between Unknown and I4
		//IL_014e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0155: Invalid comparison between Unknown and I4
		//IL_0158: Unknown result type (might be due to invalid IL or missing references)
		//IL_015f: Invalid comparison between Unknown and I4
		//IL_0173: Unknown result type (might be due to invalid IL or missing references)
		//IL_017a: Invalid comparison between Unknown and I4
		//IL_017d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0184: Invalid comparison between Unknown and I4
		((Control)this).OnKeyDown(e);
		if ((int)e.Key == 66)
		{
			_space = true;
			e.Handled = true;
		}
		else if ((int)e.Key == 72 && _lineStart.HasValue)
		{
			_lineStart = null;
			((Control)this).Invalidate();
			e.Handled = true;
		}
		else if ((int)e.Key == 72 && _poly.Count > 0)
		{
			_poly.Clear();
			((Control)this).Invalidate();
			e.Handled = true;
		}
		else if ((int)e.Key == 71 && _poly.Count > 0)
		{
			ClosePolygon();
			e.Handled = true;
		}
		else if ((int)e.Key == 6)
		{
			FitView();
			e.Handled = true;
		}
		else if ((int)e.Key == 85 || (int)e.Key == 49)
		{
			_vscale = Compat.Clamp(_vscale * (((int)e.Key == 49) ? 0.8 : 1.25), 0.0001, 1000.0);
			((Control)this).Invalidate();
			e.Handled = true;
		}
		else if (Aoi != null)
		{
			double num = (e.Shift ? (10.0 * Step) : Step);
			double num2 = (((int)e.Key == 63) ? (0.0 - num) : (((int)e.Key == 64) ? num : 0.0));
			double num3 = (((int)e.Key == 61) ? num : (((int)e.Key == 62) ? (0.0 - num) : 0.0));
			if (num2 != 0.0 || num3 != 0.0)
			{
				Aoi = Moved(Aoi, num2, num3);
				AoiChanged?.Invoke(Aoi);
				((Control)this).Invalidate();
				e.Handled = true;
			}
		}
	}
}
