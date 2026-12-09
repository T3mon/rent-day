using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static RentDay.Style;

namespace RentDay;

// The SKILLS page (K in a floor, or SKILLS in the Esc menu): the skill tree (core/SkillTree.cs), on two
// tabs, ACTIVES and PASSIVES (Tab or a click). Left: the picked node, big, with what it is, what it does, its state and what Enter will do (a moving
// preview goes in the box later). Right: the tree as icon badges, one row per skill read left to right,
// forks splitting into two lanes, scrolling when it doesn't fit. A badge shows its state three ways, so
// colour is never the only clue: ON is lit with a tick, OFF is dimmed, LOCKED is dark with a padlock.
// Cyan frames are in the game, yellow frames aren't made yet.
// To fix (Gemini): it looks too pixelated and is hard to look at. The 14 px icons are drawn at 2x and the
// small print is Silkscreen 8, all at the game's 400 x 225; it needs to read smoother and calmer.
public partial class Menu
{
	private static readonly Color NotMade = new("ffe84c");
	private static readonly Color PanelFill = new(0.04f, 0.02f, 0.08f);
	private const float Badge = 32, IconSize = 28, ColStep = 58, FirstCol = 80, LaneOffset = 18;
	private const float RowHeight = 40, ForkHeight = 76;
	private const int PreviewWidth = 138, PreviewHeight = 60, PreviewRecordFps = 15;
	private const int PreviewFrameMs = (1000 + PreviewRecordFps / 2) / PreviewRecordFps; // 1.0x at recording fps
	private const int PreviewSlowFrameMs = (2000 + PreviewRecordFps / 2) / PreviewRecordFps; // 0.5x replay pass
	private const int PreviewGapMs = 180, PreviewHit = -2;
	private static readonly string[] SkillTabs = { "ACTIVES", "PASSIVES" };
	private static readonly Rect2 TreeArea = new(156, 28, 236, 180);

	// Opens straight on the SKILLS page; closing it goes back to the game.
	public bool StartOnSkills;

	private Control _tree; // the scrolling part, clipped to TreeArea
	private int _skillTab; // 0 actives, 1 passives
	private float _treeScroll, _treeScrollTarget;
	private bool _showPicked = true; // after an arrow key: scroll the picked badge into view (not after the wheel)
	private ulong _deniedUntil; // Enter on a locked badge: its NEEDS line lights up for a moment
	private readonly Dictionary<string, Texture2D> _icons = new();
	private readonly Dictionary<string, Texture2D[]> _previews = new();
	private string _previewId;
	private int _previewClip;
	private bool _previewSlow;
	private ulong _previewClipStart;

	private Texture2D[] Previews(string id)
	{
		if (!_previews.TryGetValue(id, out Texture2D[] clips))
		{
			var found = new List<Texture2D>();
			for (int number = 1; ; number++)
			{
				string path = $"res://art/previews/{id}_{number}.png";
				if (!ResourceLoader.Exists(path))
					break;
				if (GD.Load<Texture2D>(path) is { } strip && strip.GetWidth() >= PreviewWidth)
					found.Add(strip);
			}
			_previews[id] = clips = found.ToArray();
		}
		return clips;
	}

	private void NextPreviewClip(ulong now)
	{
		Texture2D[] clips = Previews(Picked.Id);
		if (clips.Length == 0)
			return;
		AdvancePreview(clips.Length, now);
	}

	private void AdvancePreview(int clipCount, ulong now)
	{
		if (_previewClip + 1 < clipCount)
		{
			_previewClip++;
		}
		else
		{
			_previewClip = 0;
			_previewSlow = !_previewSlow; // normal speed pass, then slow-motion replay pass
		}
		_previewClipStart = now;
	}

	private Texture2D Icon(string id)
	{
		if (!_icons.TryGetValue(id, out Texture2D icon))
		{
			string path = SkillTree.IconPath(SkillTree.Get(id));
			_icons[id] = icon = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
		}
		return icon;
	}

	private bool OnTab(SkillTree.Node node) => node.Kind == SkillTree.Kind.Passive == (_skillTab == 1);

	private int TabRows => SkillTree.Nodes.Where(OnTab).Max(node => node.Row) + 1;

	// Where each row starts in the scrolling content, and how tall the whole tab is.
	private float RowTop(int row)
	{
		float y = 4;
		for (int r = 0; r < row; r++)
			y += RowSize(r);
		return y;
	}

	private float RowSize(int row) => SkillTree.Nodes.Any(node => OnTab(node) && node.Row == row && node.Lane != 0) ? ForkHeight : RowHeight;

	private float TreeHeight => RowTop(TabRows) + 4;

	// A badge's centre in the scrolling content.
	private Vector2 BadgeAt(SkillTree.Node node) =>
		new(FirstCol + node.Col * ColStep, RowTop(node.Row) + RowSize(node.Row) / 2f + node.Lane * LaneOffset);

	private SkillTree.Node Picked => SkillTree.Nodes[Math.Clamp(_sel, 0, SkillTree.Nodes.Length - 1)];

	private void DrawSkills(ulong now)
	{
		this.R(0, 0, W, H, new Color(0f, 0f, 0f, 0.8f)); // the game behind barely shows
		float tabX = 12;
		for (int i = 0; i < SkillTabs.Length; i++)
		{
			float tabWidth = Width(SkillTabs[i]);
			if (_skillTab == i)
			{
				this.R(tabX - 4, 6, tabWidth + 8, 15, Colors.White);
				this.Text(SkillTabs[i], tabX, 18, OsdFont, 16, Ink);
			}
			else
			{
				this.Osd(SkillTabs[i], tabX, 18, Dim);
			}
			_hits.Add((new Rect2(tabX - 4, 6, tabWidth + 8, 15), -1, i, -1));
			tabX += tabWidth + 16;
		}
		// Clickable KEYMAP shortcut button right in the Skills header
		const float kmW = 46f;
		float kmX = tabX - 2f;
		this.R(kmX, 7, kmW, 12, KeyIdleFill);
		this.Outline(kmX, 7, kmW, 12, KeyViolet);
		this.Text("KEYMAP", kmX + kmW / 2f, 16, SmallFont, 8, KeyViolet, HorizontalAlignment.Center);
		_hits.Add((new Rect2(kmX, 7, kmW, 12), KeymapHitOpenFromSkills, -1, -1));

		this.Text($"1/2 PAGE   ENTER SWITCH   {KeyName("skill_tree", 0)}/ESC CLOSE", W - 8, 16, SmallFont, 8, Dim, HorizontalAlignment.Right);
		this.R(8, 23, W - 16, 1, Track);
		DrawDetails(Picked, now);
		DrawLegend();

		if (_tree == null)
		{
			_tree = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore, Position = TreeArea.Position, Size = TreeArea.Size };
			_tree.Draw += DrawTree;
			AddChild(_tree);
		}
		_tree.Visible = true;
		_tree.QueueRedraw();

		// bring the picked badge into view, and the scrollbar beside the tree when it doesn't fit
		float most = Mathf.Max(0f, TreeHeight - TreeArea.Size.Y);
		if (_showPicked)
		{
			float y = BadgeAt(Picked).Y;
			_treeScrollTarget = Mathf.Clamp(Mathf.Clamp(_treeScrollTarget, y + Badge / 2f + 8 - TreeArea.Size.Y, y - Badge / 2f - 8), 0f, most);
			_showPicked = false;
		}
		if (most > 0f)
		{
			float barHeight = TreeArea.Size.Y * TreeArea.Size.Y / TreeHeight;
			this.R(W - 6, TreeArea.Position.Y, 2, TreeArea.Size.Y, Track);
			this.R(W - 6, TreeArea.Position.Y + (TreeArea.Size.Y - barHeight) * _treeScroll / most, 2, barHeight, Soft);
		}
	}

	private void DrawTree()
	{
		_treeScroll = Mathf.Abs(_treeScrollTarget - _treeScroll) < 0.5f ? _treeScrollTarget : Mathf.Lerp(_treeScroll, _treeScrollTarget, 0.3f);
		float scroll = Mathf.Round(_treeScroll);
		Control on = _tree;
		ulong now = Time.GetTicksMsec();

		if (_skillTab == 0)
		{
			for (int row = 0; row < SkillTree.RowNames.Length; row++)
				on.Text(SkillTree.RowNames[row], 2, RowTop(row) + RowSize(row) / 2f - scroll + 3, SmallFont, 8, Dim);
		}
		else
		{
			on.Text("ALWAYS", 2, RowHeight / 2f - scroll, SmallFont, 8, Dim);
			on.Text("WORKING", 2, RowHeight / 2f - scroll + 10, SmallFont, 8, Dim);
		}

		// the lines from each badge to the ones it opens; a fork splits halfway
		foreach (SkillTree.Node node in SkillTree.Nodes.Where(OnTab))
		{
			foreach (string need in node.Needs)
			{
				SkillTree.Node before = SkillTree.Get(need);
				Vector2 from = BadgeAt(before) + new Vector2(Badge / 2f + 2, -scroll), to = BadgeAt(node) - new Vector2(Badge / 2f + 2, scroll);
				Color line = SkillTree.Has(need) ? Soft : Track;
				float split = Mathf.Round((from.X + to.X) / 2f);
				on.R(from.X, from.Y, split - from.X, 1, line);
				on.R(split, Mathf.Min(from.Y, to.Y), 1, Mathf.Abs(to.Y - from.Y) + 1, line);
				on.R(split, to.Y, to.X - split, 1, line);
			}
		}

		for (int i = 0; i < SkillTree.Nodes.Length; i++)
		{
			SkillTree.Node node = SkillTree.Nodes[i];
			if (!OnTab(node))
				continue;
			Vector2 centre = BadgeAt(node) - new Vector2(0, scroll);
			DrawBadge(on, node, centre, _sel == i, now);
			var hit = new Rect2(TreeArea.Position + centre - Vector2.One * (Badge / 2f + 2), Vector2.One * (Badge + 4));
			if (TreeArea.Encloses(hit)) // only badges fully in view can be pointed at
				_hits.Add((hit, i, -1, -1));
		}
	}

	private void DrawBadge(CanvasItem on, SkillTree.Node node, Vector2 centre, bool picked, ulong now)
	{
		float x = centre.X - Badge / 2f, y = centre.Y - Badge / 2f;
		bool lit = SkillTree.Has(node.Id), locked = !lit && SkillTree.Missing(node.Id).Any();
		Color frame = node.Built ? Cyan : NotMade;
		on.R(x, y, Badge, Badge, lit ? frame with { A = 0.22f } : PanelFill);
		on.Outline(x, y, Badge, Badge, locked ? Track : lit ? frame : frame with { A = 0.6f });
		if (lit)
			on.Outline(x + 1, y + 1, Badge - 2, Badge - 2, frame with { A = 0.35f });
		if (Icon(node.Id) is { } icon)
		{
			Color tint = lit ? Colors.White : locked ? new Color(1f, 1f, 1f, 0.18f) : new Color(0.75f, 0.75f, 0.75f, 0.6f);
			on.DrawTextureRect(icon, new Rect2(x + (Badge - IconSize) / 2f, y + (Badge - IconSize) / 2f, IconSize, IconSize), false, tint);
		}
		if (lit)
			Tick(on, x + Badge - 9, y - 2, frame);
		else if (locked)
			Padlock(on, x + Badge - 9, y + Badge - 7, Dim);
		if (picked)
		{
			on.Outline(x - 2, y - 2, Badge + 4, Badge + 4, Colors.White);
			if (now / 400 % 2 == 0 || !Settings.Flashes)
				on.Outline(x - 3, y - 3, Badge + 6, Badge + 6, Colors.White);
		}
	}

	// A tick on an ink patch at a badge's top-right corner: this one is on.
	private static void Tick(CanvasItem on, float x, float y, Color color)
	{
		on.R(x, y, 10, 8, Ink);
		(int dx, int dy)[] dots = { (1, 4), (2, 5), (3, 6), (4, 5), (5, 4), (6, 3), (7, 2), (8, 1) };
		foreach ((int dx, int dy) in dots)
		{
			on.R(x + dx, y + dy, 1, 1, color);
			on.R(x + dx, y + dy - 1, 1, 1, color);
		}
	}

	// A 7 x 8 padlock on an ink patch: the shackle, then the body with its keyhole.
	private static void Padlock(CanvasItem on, float x, float y, Color color)
	{
		on.R(x - 1, y - 1, 9, 10, Ink);
		on.Outline(x + 1, y, 5, 4, color);
		on.R(x, y + 3, 7, 5, color);
		on.R(x + 3, y + 5, 1, 2, Ink);
	}

	// The panel on the left: live looping gameplay preview (or icon fallback for unbuilt nodes),
	// then what it is, what it does, and what Enter does.
	private void DrawDetails(SkillTree.Node node, ulong now)
	{
		const float left = 8, width = 140;
		DrawPreview(node, left, width, now);

		this.Osd(node.Name, left, 104, Colors.White);
		if (node.Kind == SkillTree.Kind.Skill)
		{
			string key = KeyName(node.Id, 0);
			float labelX = left + this.Text("SKILL", left, 115, SmallFont, 8, Dim) + 8f;
			float keyW = key is "LMB" or "RMB" or "MMB" ? 7f : Math.Max(11f, Width(key, SmallFont, 8) + 6f);
			Keycap(key, labelX + keyW / 2f, 112f);
			_hits.Add((new Rect2(labelX - 2f, 106f, keyW + 4f, 13f), KeymapHitOpenFromSkills, -1, -1));
		}
		else
		{
			string kind = node.Kind == SkillTree.Kind.Upgrade
				? $"UPGRADE OF {SkillTree.RowNames[node.Row]}"
				: "PASSIVE   ALWAYS WORKING";
			this.Text(kind, left, 114, SmallFont, 8, Dim);
		}
		float y = 128;
		if (SkillTree.Twin(node) is { } twin)
		{
			this.Text($"{node.Style} STYLE   OR {twin.Name}", left, y - 1, SmallFont, 8, Magenta);
			y += 11;
		}
		foreach (string line in Wrap(node.Text, width))
		{
			this.Text(line, left, y, OsdFont, 16, Soft);
			y += 11;
		}

		bool lit = SkillTree.Has(node.Id);
		string[] missing = SkillTree.Missing(node.Id).Select(need => need.Name).ToArray();
		bool denied = now < _deniedUntil;
		if (!node.Built)
			this.Text("NOT IN THE GAME YET", left, 190, SmallFont, 8, NotMade);
		(string state, Color color) = lit ? ("ON", Cyan) : missing.Length > 0 ? ("LOCKED", denied ? Pink : Dim) : ("OFF", Colors.White);
		this.Text(state, left, 202, SmallFont, 8, color);
		string action = lit ? "ENTER  TURN OFF"
			: missing.Length > 0 ? $"NEEDS {string.Join(" AND ", missing)}"
			: SkillTree.Twin(node) is { } other && SkillTree.Has(other.Id) ? $"ENTER  SWAP FOR {other.Name}"
			: "ENTER  TURN ON";
		this.Text(action, left, 214, SmallFont, 8, !lit && missing.Length > 0 ? (denied ? Pink : Dim) : Colors.White);
	}

	// Looping 138x60 native-pixel gameplay preview monitor (auto-cycles through art/previews/<id>_*.png).
	// Clicking the monitor skips straight to the next clip; unbuilt nodes without strips fall back to their icon.
	private void DrawPreview(SkillTree.Node node, float left, float width, ulong now)
	{
		this.R(left, 28, width, 62, PanelFill);
		Texture2D[] clips = Previews(node.Id);
		if (clips.Length == 0)
		{
			this.Outline(left, 28, width, 62, Track);
			if (Icon(node.Id) is { } icon)
				DrawTextureRect(icon, new Rect2(left + width / 2f - 28, 31, 56, 56), false);
			return;
		}

		if (_previewId != node.Id)
		{
			_previewId = node.Id;
			_previewClip = 0;
			_previewSlow = false;
			_previewClipStart = now;
		}
		_previewClip %= clips.Length;

		Texture2D strip = clips[_previewClip];
		int frameCount = Math.Max(1, strip.GetWidth() / PreviewWidth);
		int frameMs = _previewSlow ? PreviewSlowFrameMs : PreviewFrameMs;
		ulong clipMs = (ulong)(frameCount * frameMs);
		ulong elapsed = now >= _previewClipStart ? now - _previewClipStart : 0;
		if (elapsed >= clipMs + PreviewGapMs)
		{
			AdvancePreview(clips.Length, now);
			strip = clips[_previewClip];
			frameCount = Math.Max(1, strip.GetWidth() / PreviewWidth);
			frameMs = _previewSlow ? PreviewSlowFrameMs : PreviewFrameMs;
			clipMs = (ulong)(frameCount * frameMs);
			elapsed = 0;
		}

		if (elapsed < clipMs)
		{
			int frame = Math.Min(frameCount - 1, (int)(elapsed / (ulong)frameMs));
			DrawTextureRectRegion(
				strip,
				new Rect2(left + 1, 29, PreviewWidth, PreviewHeight),
				new Rect2(frame * PreviewWidth, 0, PreviewWidth, PreviewHeight));
		}
		else if (Settings.Flashes)
		{
			// Brief VCR tape cut between clips.
			float barY = 34 + (now / 25 % 50);
			this.R(left + 1, barY, PreviewWidth, 1, Soft with { A = 0.25f });
		}

		// Slow-motion replay indicator in the top-left corner of the monitor during the 0.5x pass.
		if (_previewSlow)
		{
			const string tag = "0.5X";
			float tagW = Style.Width(tag, SmallFont, 8) + 6f;
			this.R(left + 3, 31, tagW, 9, Ink with { A = 0.82f });
			this.Text(tag, left + 3 + tagW / 2f, 38, SmallFont, 8, Cyan, HorizontalAlignment.Center);
		}

		// Subtle VCR clip pips in the bottom-right corner; clicking the monitor advances to the next clip/pass.
		if (clips.Length > 1)
		{
			float pipSpan = clips.Length * 5 + 3;
			float pipLeft = left + width - 3 - pipSpan;
			float pipTop = 28 + 62 - 9;
			this.R(pipLeft, pipTop, pipSpan, 6, Ink with { A = 0.78f });
			for (int i = 0; i < clips.Length; i++)
				this.R(pipLeft + 2 + i * 5, pipTop + 2, 3, 2, i == _previewClip ? (_previewSlow ? Magenta : Cyan) : Dim);
		}
		_hits.Add((new Rect2(left, 28, width, 62), PreviewHit, -1, -1));

		this.Outline(left, 28, width, 62, node.Built ? Cyan with { A = 0.7f } : Track);
	}

	private static IEnumerable<string> Wrap(string text, float width)
	{
		string line = "";
		foreach (string word in text.Split(' '))
		{
			string longer = line.Length == 0 ? word : line + " " + word;
			if (line.Length > 0 && Width(longer) > width)
			{
				yield return line;
				line = word;
			}
			else
			{
				line = longer;
			}
		}
		if (line.Length > 0)
			yield return line;
	}

	// Under the tree: what the frames and marks mean.
	private void DrawLegend()
	{
		float x = TreeArea.Position.X + 2, y = 219;
		this.Outline(x, y - 6, 6, 6, Cyan);
		x += 9 + this.Text("IN GAME", x + 9, y, SmallFont, 8, Dim) + 8;
		this.Outline(x, y - 6, 6, 6, NotMade);
		x += 9 + this.Text("NOT MADE YET", x + 9, y, SmallFont, 8, Dim) + 8;
		Tick(this, x - 1, y - 8, Cyan);
		x += 10 + this.Text("ON", x + 10, y, SmallFont, 8, Dim) + 8;
		Padlock(this, x, y - 7, Dim);
		this.Text("LOCKED", x + 10, y, SmallFont, 8, Dim);
	}

	// Arrow keys on the SKILLS page: the nearest badge that way, sideways distance counting double.
	private void WalkTree(Vector2 way)
	{
		Vector2 from = BadgeAt(Picked);
		int best = -1;
		float bestScore = float.MaxValue;
		for (int i = 0; i < SkillTree.Nodes.Length; i++)
		{
			if (!OnTab(SkillTree.Nodes[i]))
				continue;
			Vector2 offset = BadgeAt(SkillTree.Nodes[i]) - from;
			float ahead = offset.Dot(way);
			if (ahead <= 0.5f)
				continue;
			float score = ahead + 2f * Mathf.Abs(offset.Cross(way));
			if (score < bestScore)
				(best, bestScore) = (i, score);
		}
		if (best >= 0)
			_sel = best;
		_showPicked = true;
	}

	// Tab (or a click on one): the other page, starting on its first badge at the top.
	private void SkillTabTo(int tab)
	{
		_skillTab = tab;
		_sel = Array.FindIndex(SkillTree.Nodes, OnTab);
		_treeScroll = _treeScrollTarget = 0f;
	}

	// The mouse wheel over the SKILLS page scrolls the tree.
	private void ScrollTree(int dir) =>
		_treeScrollTarget = Mathf.Clamp(_treeScrollTarget + dir * 24f, 0f, Mathf.Max(0f, TreeHeight - TreeArea.Size.Y));

	private void SwitchSkill()
	{
		if (!SkillTree.Toggle(Picked.Id))
			_deniedUntil = Time.GetTicksMsec() + 900;
	}
}
