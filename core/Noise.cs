using System.Collections.Generic;
using Godot;

namespace RentDay;

// Gunshots alert up to three hearing enemies within earshot with the shortest walk to the shot.
public static class Noise
{
	private const int Comers = 3;
	private static readonly List<Enemy> Heard = new(16);

	public static void Make(Node from, Vector2 where, float radius)
	{
		if (DevSettings.Current.ShowEnemyInfo)
			NoiseRing.Show(from, where, radius);
		if (!DevSettings.Current.EnemiesHearShots)
			return;

		Heard.Clear();
		float rSq = radius * radius;
		for (int i = 0; i < Enemy.All.Count; i++)
		{
			Enemy enemy = Enemy.All[i];
			if (enemy.GlobalPosition.DistanceSquaredTo(where) > rSq)
				continue;
			enemy.HearBang();
			if (enemy.CanHear)
				Heard.Add(enemy);
		}
		if (Heard.Count <= Comers)
		{
			for (int i = 0; i < Heard.Count; i++)
				Heard[i].Hear(where);
			return;
		}
		Enemy e0 = null, e1 = null, e2 = null;
		float d0 = float.PositiveInfinity, d1 = float.PositiveInfinity, d2 = float.PositiveInfinity;
		for (int i = 0; i < Heard.Count; i++)
		{
			Enemy enemy = Heard[i];
			float len = LevelGrid.WalkLength(enemy.GlobalPosition, where);
			if (len < d0) { e2 = e1; d2 = d1; e1 = e0; d1 = d0; e0 = enemy; d0 = len; }
			else if (len < d1) { e2 = e1; d2 = d1; e1 = enemy; d1 = len; }
			else if (len < d2) { e2 = enemy; d2 = len; }
		}
		e0?.Hear(where);
		e1?.Hear(where);
		e2?.Hear(where);
	}
}
