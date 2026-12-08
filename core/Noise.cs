using System.Collections.Generic;
using Godot;

namespace RentDay;

// Gunshots are loud. Of the enemies within earshot who'd come running, the three with the shortest
// walk to the shot come to see what happened (the rest stay at what they're doing).
// Sound goes through walls on purpose: a loud gun can draw enemies from the next rooms.
public static class Noise
{
	private const int Comers = 3;
	private static readonly List<Enemy> Heard = new(16); // reused so gunshots don't allocate

	public static void Make(Node from, Vector2 where, float radius)
	{
		if (DevSettings.Current.ShowEnemyInfo)
			NoiseRing.Show(from, where, radius);
		if (!DevSettings.Current.EnemiesHearShots)
			return;

		Heard.Clear();
		float radiusSq = radius * radius;
		for (int i = 0; i < Enemy.All.Count; i++)
		{
			Enemy enemy = Enemy.All[i];
			if (enemy.GlobalPosition.DistanceSquaredTo(where) > radiusSq)
				continue;
			enemy.HearBang();
			if (enemy.CanHear)
				Heard.Add(enemy);
		}

		// When three or fewer enemies heard it, they all come and we can skip measuring walk distances.
		if (Heard.Count <= Comers)
		{
			for (int i = 0; i < Heard.Count; i++)
				Heard[i].Hear(where);
			return;
		}

		Enemy first = null;
		Enemy second = null;
		Enemy third = null;
		float firstDist = float.PositiveInfinity;
		float secondDist = float.PositiveInfinity;
		float thirdDist = float.PositiveInfinity;
		for (int i = 0; i < Heard.Count; i++)
		{
			Enemy enemy = Heard[i];
			float walkLength = LevelGrid.WalkLength(enemy.GlobalPosition, where);
			if (walkLength < firstDist)
			{
				third = second;
				thirdDist = secondDist;
				second = first;
				secondDist = firstDist;
				first = enemy;
				firstDist = walkLength;
			}
			else if (walkLength < secondDist)
			{
				third = second;
				thirdDist = secondDist;
				second = enemy;
				secondDist = walkLength;
			}
			else if (walkLength < thirdDist)
			{
				third = enemy;
				thirdDist = walkLength;
			}
		}
		first?.Hear(where);
		second?.Hear(where);
		third?.Hear(where);
	}
}
