using System;
using System.Linq;
using Xunit;

namespace ReversiForm.Tests
{
	/// <summary>
	/// The CPU that reads the answers of the other color. Near the end it must play as well as a
	/// search of every game, which is written here on its own.
	/// </summary>
	public class ReversiSearchTest
	{
		private const int Size = 6;
		// Black loses 16 to 20 with square 16, because white then takes square 18, and wins 19 to 17
		// with square 18. Square 16 turns more stones at once, and if white never moved, both would win.
		private const string Position = "121122" + "222111" + "122201" + "011121" + "221121" + "212122";

		private static int[] Stones(int turn)
		{
			return Position.Select(c => c == '0' ? 0 : (c - '1' + turn) % 2 + 1).ToArray();
		}

		[Theory]
		[InlineData(0)]
		[InlineData(1)]
		public void ItFindsTheOnlyWinningMoveForBothColors(int turn)
		{
			for (var seed = 0; seed < 10; seed++)
			{
				Assert.Equal(18, new ReversiSearch(Stones(turn), Size, new Random(seed)).best(new[] { 16, 18 }, turn + 1, 500));
				Assert.Equal(18, new ReversiSearch(Stones(turn), Size, new Random(seed)).best(new[] { 18, 16 }, turn + 1, 500));
			}
		}

		[Fact]
		public void TheOnlyMoveIsTakenAndTheInputIsNotChanged()
		{
			var stones = Stones(0);
			var search = new ReversiSearch(stones, Size, new Random(1));

			Assert.Equal(16, search.best(new[] { 16 }, 1, 500));
			Assert.Equal(18, search.best(new[] { 16, 18 }, 1, 500));
			Assert.Equal(18, search.best(new[] { 16, 18 }, 1, 500)); // each game starts from the same board
			Assert.Equal(Stones(0), stones);
		}

		[Theory]
		[InlineData(1)]
		[InlineData(2)]
		public void TheEndOfTheGameIsPlayedPerfectly(int color)
		{
			var passes = 0;
			for (var seed = 0; seed < 40; seed++)
			{
				var random = new Random(seed);
				var stones = LatePosition(random, 7);
				var moves = Moves(stones, color);
				if (moves.Length < 2) continue;
				var results = moves.Select(m => -Best(Put(stones, m, color), 3 - color, ref passes)).ToArray();

				var move = new ReversiSearch(stones, Size, random).best(moves, color, 5000000);

				Assert.Equal(results.Max(), results[Array.IndexOf(moves, move)]);
			}
			Assert.True(passes > 0);
		}

		/// <summary>A board filled by random moves of both colors until some squares are left.</summary>
		private static int[] LatePosition(Random random, int left)
		{
			var stones = new int[Size * Size];
			stones[14] = stones[21] = 1;
			stones[15] = stones[20] = 2;
			for (var color = 1; stones.Count(s => s == 0) > left; color = 3 - color)
			{
				var moves = Moves(stones, color);
				if (moves.Length != 0) stones = Put(stones, moves[random.Next(moves.Length)], color);
				else if (Moves(stones, 3 - color).Length == 0) break;
			}
			return stones;
		}

		/// <summary>The stones ahead at the end when both colors play the best moves.</summary>
		private static int Best(int[] stones, int color, ref int passes)
		{
			var moves = Moves(stones, color);
			if (moves.Length == 0)
			{
				if (Moves(stones, 3 - color).Length == 0) return stones.Count(s => s == color) - stones.Count(s => s == 3 - color);
				passes++;
				return -Best(stones, 3 - color, ref passes);
			}
			var best = -Size * Size;
			foreach (var move in moves) best = Math.Max(best, -Best(Put(stones, move, color), 3 - color, ref passes));
			return best;
		}

		private static int[] Moves(int[] stones, int color)
		{
			return Enumerable.Range(0, stones.Length).Where(i => stones[i] == 0 && !Put(stones, i, color).SequenceEqual(stones)).ToArray();
		}

		/// <summary>The board after a move, or the same board when nothing turns.</summary>
		private static int[] Put(int[] stones, int move, int color)
		{
			var after = (int[])stones.Clone();
			for (var d = 0; d < 9; d++)
			{
				int dy = d / 3 - 1, dx = d % 3 - 1, y = move / Size + dy, x = move % Size + dx, count = 0;
				if (d == 4) continue;
				bool Inside() => y >= 0 && x >= 0 && y < Size && x < Size;
				for (; Inside() && stones[y * Size + x] == 3 - color; y += dy, x += dx) count++;
				if (count == 0 || !Inside() || stones[y * Size + x] != color) continue;
				for (; count >= 0; count--) after[(move / Size + count * dy) * Size + move % Size + count * dx] = color;
				after[move] = color;
			}
			return after;
		}

		[Theory]
		[InlineData(8)]
		[InlineData(20)]
		public void ACornerIsTaken(int size)
		{
			// Black can take the corner 0, or make an opening move in the middle.
			var stones = new int[size * size];
			stones[1] = 2;
			stones[2] = 1;
			var middle = size * (size / 2) + size / 2;
			stones[middle] = stones[middle - size - 1] = 1;
			stones[middle - 1] = stones[middle - size] = 2;

			foreach (var budget in new[] { 0, ReversiSearch.budget(3) })
				Assert.Equal(0, new ReversiSearch(stones, size, new Random(1)).best(new[] { middle - 2, 0 }, 1, budget));
		}

		[Fact]
		public void WithoutABudgetOrWithANewGameWaitingAMoveStillComes()
		{
			var moves = new[] { 16, 18 };
			Assert.Contains(new ReversiSearch(Stones(0), Size, new Random(1)).best(moves, 1, 0), moves);
			var asked = 0;
			var watch = System.Diagnostics.Stopwatch.StartNew();
			var start = new int[400];
			start[189] = start[210] = 1;
			start[190] = start[209] = 2;
			var openings = new[] { 170, 191, 208, 229 };
			Assert.Contains(new ReversiSearch(start, 20, new Random(1), () => { asked++; return true; }).best(openings, 1, int.MaxValue), openings);
			Assert.True(asked > 0);
			Assert.True(watch.ElapsedMilliseconds < 5000);
		}

		[Fact]
		public void AStrongerCpuTriesMore()
		{
			Assert.True(ReversiSearch.budget(3) > 0);
			Assert.True(ReversiSearch.budget(3, 20) >= ReversiSearch.budget(3) * 6); // a bigger board has more squares to read
			Assert.True(ReversiSearch.budget(2, 20) >= ReversiSearch.budget(3, 20) * 4);
			Assert.True(ReversiSearch.budget(2) >= ReversiSearch.budget(3) * 4);
		}

		[Theory]
		[InlineData(3, 1)]
		[InlineData(3, 2)]
		[InlineData(2, 2)]
		public void AWholeGameIsPlayedToTheEnd(int type, int player)
		{
			var play = new ReversiPlay();
			play.mSetting.mMode = 0;
			play.mSetting.mType = 3;
			play.mSetting.mPlayer = player;
			play.mSetting.mMasuCnt = 6;
			play.mSetting.mGameSpd = 0;
			play.mSetting.mEndAnim = 0;
			play.reset();
			for (var i = 0; i < 40 && play.mGameEndSts == 0; i++)
			{
				if (play.mReversi.getHistoryCnt() >= 20) play.mSetting.mType = type; // the strong CPU thinks longer
				Assert.Equal(0, play.mReversi.getColorEna(player));
				var point = play.mReversi.getPoint(player, 0);
				play.reversiPlay(point.y, point.x);
			}

			Assert.Equal(1, play.mGameEndSts);
			Assert.NotEqual(0, play.mReversi.getGameEndSts());
		}
	}
}
