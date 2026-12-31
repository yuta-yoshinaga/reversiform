using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace ReversiForm.Tests
{
	/// <summary>
	/// Board rules of MyReversi. The expected boards are written by hand:
	/// '.' empty, 'B' black, 'W' white. They are not taken from ReversiConst.
	/// </summary>
	public class MyReversiTest
	{
		private const int None = 0;
		private const int Black = 1;
		private const int White = 2;

		private static readonly string[] Opening =
		{
			"........",
			"........",
			"........",
			"...BW...",
			"...WB...",
			"........",
			"........",
			"........",
		};

		private static MyReversi NewGame()
		{
			return new MyReversi(8, 20);
		}

		private static string[] Board(MyReversi game, int size)
		{
			return Enumerable.Range(0, size)
				.Select(y => string.Concat(Enumerable.Range(0, size).Select(x => ".BW"[game.getMasuSts(y, x)])))
				.ToArray();
		}

		private static List<string> Moves(MyReversi game, int color)
		{
			return Enumerable.Range(0, game.getPointCnt(color))
				.Select(i => game.getPoint(color, i))
				.Select(p => p.y + "," + p.x)
				.ToList();
		}

		[Fact]
		public void NewGameStartsWithTwoStonesEach()
		{
			var game = NewGame();

			Assert.Equal(Opening, Board(game, 8));
			Assert.Equal(2, game.getBetCnt(Black));
			Assert.Equal(2, game.getBetCnt(White));
			Assert.Equal(0, game.getHistoryCnt());
			Assert.Equal(0, game.getGameEndSts());
		}

		[Fact]
		public void OpeningOffersFourMovesToEachColor()
		{
			var game = NewGame();

			Assert.Equal(new[] { "2,4", "3,5", "4,2", "5,3" }, Moves(game, Black));
			Assert.Equal(new[] { "2,3", "3,2", "4,5", "5,4" }, Moves(game, White));
		}

		[Fact]
		public void MovesFlipTheStonesBetween()
		{
			var game = NewGame();

			Assert.Equal(0, game.setMasuSts(Black, 2, 4));
			Assert.Equal(new[]
			{
				"........",
				"........",
				"....B...",
				"...BB...",
				"...WB...",
				"........",
				"........",
				"........",
			}, Board(game, 8));
			Assert.Equal(4, game.getBetCnt(Black));
			Assert.Equal(1, game.getBetCnt(White));

			Assert.Equal(0, game.setMasuSts(White, 2, 3));
			Assert.Equal(new[]
			{
				"........",
				"........",
				"...WB...",
				"...WB...",
				"...WB...",
				"........",
				"........",
				"........",
			}, Board(game, 8));
			Assert.Equal(3, game.getBetCnt(Black));
			Assert.Equal(3, game.getBetCnt(White));
		}

		[Fact]
		public void HistoryRecordsEachMove()
		{
			var game = NewGame();
			game.setMasuSts(Black, 2, 4);
			game.setMasuSts(White, 2, 3);

			Assert.Equal(2, game.getHistoryCnt());
			Assert.Equal(Black, game.getHistory(0).color);
			Assert.Equal(2, game.getHistory(0).point.y);
			Assert.Equal(4, game.getHistory(0).point.x);
			Assert.Equal(White, game.getHistory(1).color);
			Assert.Equal(2, game.getHistory(1).point.y);
			Assert.Equal(3, game.getHistory(1).point.x);
		}

		[Theory]
		[InlineData(3, 3)] // already taken
		[InlineData(0, 0)] // touches no stone
		[InlineData(2, 3)] // legal for white only
		[InlineData(-1, 0)] // outside the board
		public void IllegalMoveIsRefusedAndChangesNothing(int y, int x)
		{
			var game = NewGame();

			Assert.Equal(-1, game.setMasuSts(Black, y, x));

			Assert.Equal(Opening, Board(game, 8));
			Assert.Equal(0, game.getHistoryCnt());
		}

		[Fact]
		public void ChangingTheBoardSizeStartsANewGame()
		{
			var game = NewGame();
			game.setMasuSts(Black, 2, 4);

			Assert.Equal(0, game.setMasuCnt(6));

			Assert.Equal(new[]
			{
				"......",
				"......",
				"..BW..",
				"..WB..",
				"......",
				"......",
			}, Board(game, 6));
			Assert.Equal(0, game.getHistoryCnt());
		}

		[Theory]
		[InlineData(20, 0)]
		[InlineData(0, 20)]
		[InlineData(-1, 0)]
		[InlineData(0, -1)]
		public void SquaresOutsideTheLargestBoardAreRefused(int y, int x)
		{
			var game = new MyReversi(20, 20);

			Assert.Equal(-1, game.getMasuSts(y, x));
			Assert.Equal(-1, game.getMasuStsOld(y, x));
			Assert.Equal(0, game.getMasuStsEna(Black, y, x));
			Assert.Equal(-1, game.getMasuStsCnt(Black, y, x));
			Assert.Equal(0, game.getPassEna(Black, y, x));
			Assert.Null(game.getPointAnz(Black, y, x));
			Assert.Equal(-1, game.setMasuSts(Black, y, x));
		}

		[Fact]
		public void TheLastSquareIsOnTheBoard()
		{
			var game = new MyReversi(20, 20);
			game.setMasuStsForcibly(White, 19, 19);

			Assert.Equal(White, game.getMasuSts(19, 19));
			Assert.Equal(None, game.getMasuStsOld(19, 19));
			Assert.Equal(0, game.getMasuStsCnt(Black, 19, 19));
			Assert.NotNull(game.getPointAnz(Black, 19, 19));
		}

		[Fact]
		public void ListsEndAtTheNumberOfSquares()
		{
			var game = new MyReversi(20, 20);

			Assert.NotNull(game.getPoint(Black, 399));
			Assert.Null(game.getPoint(Black, 400));
			Assert.NotNull(game.getHistory(399));
			Assert.Null(game.getHistory(400));
		}

		[Fact]
		public void MovesLeftFromALargerBoardAreRefused()
		{
			var game = new MyReversi(10, 20);
			Assert.Contains("6,4", Moves(game, Black));
			game.setMasuCnt(6);

			Assert.Equal(-1, game.setMasuSts(Black, 6, 4));
			Assert.Equal(0, game.getHistoryCnt());
		}

		[Fact]
		public void TheLargestBoardSizeIsAllowed()
		{
			var game = NewGame();

			Assert.Equal(0, game.setMasuCnt(20));
			Assert.Equal(20, game.mMasuCnt);
			Assert.Equal(-1, game.setMasuCnt(21));
			Assert.Equal(20, game.mMasuCnt);
		}

		[Fact]
		public void GameEndsWhenNeitherColorCanMove()
		{
			var game = NewGame();
			for (var y = 0; y < 8; y++)
			{
				for (var x = 0; x < 8; x++)
				{
					game.setMasuStsForcibly(None, y, x);
				}
			}
			game.setMasuStsForcibly(Black, 0, 0);
			game.AnalysisReversi(0, 0);

			Assert.Equal(1, game.getGameEndSts());
			Assert.Equal(1, game.getBetCnt(Black));
			Assert.Equal(0, game.getBetCnt(White));
		}
	}
}
