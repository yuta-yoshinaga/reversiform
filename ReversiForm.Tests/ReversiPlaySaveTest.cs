using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using Xunit;

namespace ReversiForm.Tests
{
	/// <summary>The result that goes to the record, and a game that goes on after a restart.</summary>
	public class ReversiPlaySaveTest
	{
		private const int AgainstCpu = 0;
		private const int TwoPlayers = 1;

		private static ReversiPlay New(int mode, int player = 1, int size = 8)
		{
			var play = new ReversiPlay();
			play.mSetting.mMode = mode;
			play.mSetting.mPlayer = player;
			play.mSetting.mType = 0;
			play.mSetting.mMasuCnt = size;
			play.mSetting.mGameSpd = 0;
			play.mSetting.mEndAnim = 0;
			return play;
		}

		private static ReversiPlay Game(int mode, int player = 1, int moves = 0)
		{
			var play = New(mode, player);
			play.reset();
			for (var i = 0; i < moves; i++) PlayFirstLegal(play);
			return play;
		}

		private static void PlayFirstLegal(ReversiPlay play)
		{
			var point = play.mReversi.getPoint(play.mCurColor, 0);
			play.reversiPlay(point.y, point.x);
		}

		private static string Board(ReversiPlay play)
		{
			var size = play.mSetting.mMasuCnt;
			return string.Concat(from y in Enumerable.Range(0, size) from x in Enumerable.Range(0, size) select play.mReversi.getMasuSts(y, x).ToString());
		}

		private static (int winner, int player, int level) End(int mode, int player, bool undone, params int[] counts)
		{
			var play = New(mode, player);
			play.reset();
			for (var y = 0; y < 8; y++) for (var x = 0; x < 8; x++) play.mReversi.setMasuStsForcibly(0, y, x);
			for (var i = 0; i < 2; i++) for (var x = 0; x < counts[i]; x++) play.mReversi.setMasuStsForcibly(i + 1, i * 2, x);
			play.mReversi.AnalysisReversi(0, 0);
			play.mUndone = undone ? 1 : 0;
			var results = new List<(int, int, int)>();
			var message = "";
			play.gameResult = (winner, human, level) => results.Add((winner, human, level));
			play.viewMsgDlg = (title, msg) => message += msg;
			play.reversiPlayEnd();
			play.reversiPlayEnd();
			Assert.Equal(undone && mode == AgainstCpu, message.EndsWith("\n待ったを使ったので、戦績には数えません。"));
			return Assert.Single(results);
		}

		[Fact]
		public void TheResultNamesTheWinnerTheHumanAndTheStrength()
		{
			Assert.Equal((1, 1, 0), End(AgainstCpu, 1, false, 5, 3));
			Assert.Equal((2, 1, 0), End(AgainstCpu, 1, false, 3, 5));
			Assert.Equal((1, 2, 0), End(AgainstCpu, 2, false, 5, 3));
			Assert.Equal((2, 2, 0), End(AgainstCpu, 2, false, 3, 5));
			Assert.Equal((0, 2, 0), End(AgainstCpu, 2, false, 4, 4));
		}

		[Fact]
		public void GamesThatDoNotCountHaveNoHuman()
		{
			Assert.Equal(0, End(TwoPlayers, 1, false, 5, 3).player);
			Assert.Equal(0, End(AgainstCpu, 1, true, 5, 3).player);
		}

		[Theory]
		[InlineData(TwoPlayers, 1, 5)]
		[InlineData(AgainstCpu, 1, 2)]
		[InlineData(AgainstCpu, 2, 0)] // only the opening move of the CPU
		[InlineData(AgainstCpu, 2, 2)]
		public void AGameGoesOnFromItsSave(int mode, int player, int moves)
		{
			var play = Game(mode, player, moves);
			play.mUndone = 1;
			var serializer = new XmlSerializer(typeof(ReversiSave));
			var text = new StringWriter();
			serializer.Serialize(text, play.getSave());
			var restored = New(mode, player);
			var reports = new List<string>();
			restored.moves = (record, canUndo) => reports.Add(record);

			Assert.True(restored.restore((ReversiSave)serializer.Deserialize(new StringReader(text.ToString()))));

			Assert.Equal(Board(play), Board(restored));
			Assert.Equal(play.mReversi.getHistoryCnt(), restored.mReversi.getHistoryCnt());
			Assert.Equal(play.mCurColor, restored.mCurColor);
			Assert.Equal(play.movesToKeep(), restored.movesToKeep());
			Assert.Equal(1, restored.mUndone);
			Assert.Equal(0, restored.mPlayLock);
			Assert.Equal(0, restored.mGameEndSts);
			Assert.Equal(play.getSave().mMoves, reports.Last());
			PlayFirstLegal(restored);
			Assert.True(restored.mReversi.getHistoryCnt() > play.mReversi.getHistoryCnt());
		}

		[Fact]
		public void AFinishedOrUntouchedGameIsNotSaved()
		{
			Assert.Null(Game(TwoPlayers).getSave());
			var play = Game(TwoPlayers, moves: 1);
			play.reversiPlayEnd();
			Assert.Null(play.getSave());
		}

		[Fact]
		public void ABrokenSaveIsRefused()
		{
			var good = Game(TwoPlayers, moves: 3).getSave();
			var parts = good.mMoves.Split(' ');
			var broken = new[]
			{
				null, "", " ", "x", "1", "1a", "1a0", "1a99", "9a1", "1Z3", "1a1", "1a-1", "1a99999999999",
				parts[1], // white cannot begin
				parts[0] + " " + parts[0],
				parts[0] + "  " + parts[1],
				"2" + parts[0].Substring(1),
				good.mMoves + " 2zz",
				"3" + parts[0].Substring(1),
			};
			foreach (var moves in broken)
			{
				var play = New(TwoPlayers);
				Assert.False(play.restore(new ReversiSave { mMode = good.mMode, mType = good.mType, mPlayer = good.mPlayer, mMasuCnt = good.mMasuCnt, mMoves = moves }), "accepted: " + moves);
				play.reset(); // a new game still starts
				Assert.Equal(0, play.mReversi.getHistoryCnt());
				Assert.Equal(0, play.mPlayLock);
			}
			Assert.False(New(TwoPlayers).restore(null));
		}

		[Theory]
		[InlineData(1)]
		[InlineData(2)]
		public void AMoveIsSavedBeforeTheCpuAnswersAndItAnswersAfterARestart(int player)
		{
			var play = Game(AgainstCpu, player);
			var before = play.mReversi.getHistoryCnt();
			var saves = new List<ReversiSave>();
			play.moves = (record, canUndo) => saves.Add(play.getSave());
			PlayFirstLegal(play);
			var save = saves.First();
			Assert.Equal(before + 1, save.mMoves.Split(' ').Length);
			var restored = New(AgainstCpu, player);

			Assert.True(restored.restore(save));

			Assert.StartsWith(save.mMoves + " ", restored.getSave().mMoves);
			Assert.Equal(player, restored.mCurColor);
			Assert.Equal(0, restored.mReversi.getColorEna(player));
			Assert.Equal(0, restored.mPlayLock);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void TheResultIsReportedBeforeTheEndAnimation(bool newGameWaits)
		{
			var play = Game(AgainstCpu, 1, 1);
			play.mSetting.mEndAnim = 1;
			play.mSetting.mEndDrawInterVal = 0;
			play.mSetting.mEndInterVal = 0;
			var results = 0;
			var tooEarly = false;
			System.Threading.Thread reset = null;
			play.gameResult = (winner, human, level) => results++;
			play.drawSingle = (y, x, sts, bk, text) =>
			{
				if (results == 0) tooEarly = true;
			};
			play.viewMsgDlg = (title, msg) => { };
			if (newGameWaits)
			{
				// A move holds the lock while it draws; a new game is asked for in that moment.
				play.drawSingle = (y, x, sts, bk, text) =>
				{
					if (reset != null) return;
					reset = new System.Threading.Thread(play.reset);
					reset.Start();
					System.Threading.SpinWait.SpinUntil(() => play.mResetPending != 0, 5000);
				};
				LastMoveOfBlack(play);
				play.reversiPlay(0, 2);
				Assert.True(reset.Join(20000));
			}
			else play.reversiPlayEnd();

			Assert.Equal(1, results);
			Assert.False(tooEarly);
		}

		[Theory]
		[InlineData(1)] // the human ends the game
		[InlineData(2)] // the CPU ends it
		public void TheResultIsReportedBeforeTheLastMoveIsDrawn(int player)
		{
			var play = Game(AgainstCpu, player);
			LastMoveOfBlack(play);
			var results = new List<(int, int, int)>();
			var early = 0;
			play.gameResult = (winner, human, level) => { results.Add((winner, human, level)); Assert.Null(play.getSave()); };
			play.drawSingle = (y, x, sts, bk, text) => { if (results.Count == 0) early++; };

			if (player == 1) play.reversiPlay(0, 2);
			else play.reversiPlaySub(1, 1);

			Assert.Equal((1, player, 0), Assert.Single(results));
			Assert.Equal(0, early);
		}

		[Fact]
		public void NewRulesDuringTheLastMoveDoNotChangeItsResult()
		{
			var play = Game(AgainstCpu);
			LastMoveOfBlack(play);
			var next = New(AgainstCpu, 2, 6).mSetting;
			next.mType = 1;
			var results = new List<(int, int, int)>();
			System.Threading.Thread reset = null;
			play.gameResult = (winner, human, level) => results.Add((winner, human, level));
			play.drawSingle = (y, x, sts, bk, text) =>
			{
				if (reset != null) return;
				reset = new System.Threading.Thread(() => { play.mNextSetting = next; play.applyNextSetting(); });
				reset.Start();
				Assert.True(System.Threading.SpinWait.SpinUntil(() => play.mResetPending != 0, 5000));
				Assert.NotSame(next, play.mSetting);
			};

			play.reversiPlay(0, 2);

			Assert.True(reset.Join(20000));
			Assert.Equal((1, 1, 0), Assert.Single(results));
			Assert.Same(next, play.mSetting);
			Assert.Equal(1, play.mReversi.getHistoryCnt()); // the opening of the CPU on the new board
		}

		[Fact]
		public void ANewColorKeepsTheGameAndNewRulesStartAnother()
		{
			var play = Game(TwoPlayers, moves: 2);
			play.mNextSetting = New(TwoPlayers).mSetting;
			play.applyNextSetting();
			Assert.Same(play.mNextSetting, play.mSetting);
			Assert.Equal(2, play.mReversi.getHistoryCnt());

			play.mNextSetting = New(TwoPlayers, size: 6).mSetting;
			play.applyNextSetting();
			Assert.Same(play.mNextSetting, play.mSetting);
			Assert.Equal(0, play.mReversi.getHistoryCnt());
			Assert.Equal(0, play.mPlayLock);
		}

		/// <summary>The settings change twice while a move is drawn. Only the last ones count.</summary>
		[Theory]
		[InlineData(6, 8)] // new rules, and back again
		[InlineData(8, 6)] // a color, then new rules
		[InlineData(6, 10)]
		public void TheLastSettingsWin(int first, int second)
		{
			var play = Game(TwoPlayers, moves: 1);
			var last = New(TwoPlayers, size: second).mSetting;
			var waiting = new List<System.Threading.Thread>();
			play.drawSingle = (y, x, sts, bk, text) =>
			{
				if (waiting.Count != 0) return;
				foreach (var setting in new[] { New(TwoPlayers, size: first).mSetting, last })
				{
					play.mNextSetting = setting;
					var thread = new System.Threading.Thread(play.applyNextSetting);
					waiting.Add(thread);
					thread.Start();
					Assert.True(System.Threading.SpinWait.SpinUntil(() => thread.ThreadState == System.Threading.ThreadState.WaitSleepJoin, 5000));
				}
			};

			PlayFirstLegal(play);

			Assert.All(waiting, thread => Assert.True(thread.Join(20000)));
			Assert.Same(last, play.mSetting);
			Assert.Equal(second * second, Board(play).Length);
			Assert.Equal(4 + play.mReversi.getHistoryCnt(), Board(play).Count(c => c != '0'));
			Assert.Equal(0, play.mResetPending);
			Assert.Equal(0, play.mPlayLock);
			PlayFirstLegal(play);
			Assert.True(play.mReversi.getHistoryCnt() > 0);
		}

		/// <summary>Black ends the game with the square 0, 2.</summary>
		private static void LastMoveOfBlack(ReversiPlay play)
		{
			for (var y = 0; y < 8; y++) for (var x = 0; x < 8; x++) play.mReversi.setMasuStsForcibly(0, y, x);
			play.mReversi.setMasuStsForcibly(1, 0, 0);
			play.mReversi.setMasuStsForcibly(2, 0, 1);
			play.mReversi.AnalysisReversi(0, 0);
		}

		/// <summary>On a board of 6 squares black must pass after the 8th move of this game.</summary>
		[Theory]
		[InlineData("", 2)]
		[InlineData(" 2b2", 1)]
		public void AGameGoesOnAfterAPass(string last, int color)
		{
			var moves = "1b4 2d5 1e6 2d6 1e3 2f6 1e5 2f4" + last;
			var play = New(TwoPlayers, size: 6);

			Assert.True(play.restore(new ReversiSave { mMode = TwoPlayers, mType = 0, mPlayer = 1, mMasuCnt = 6, mMoves = moves }));

			Assert.Equal(color, play.mCurColor);
			Assert.Equal(moves, play.getSave().mMoves);
			Assert.Equal(0, play.mReversi.getColorEna(color));
		}

		[Fact]
		public void OnlyAChangeOfTheRulesStartsANewGame()
		{
			var play = Game(AgainstCpu, 1, 1);
			ReversiSetting Changed(System.Action<ReversiSetting> change)
			{
				var setting = New(AgainstCpu).mSetting;
				change(setting);
				return setting;
			}

			Assert.True(play.canContinue(Changed(s => { })));
			Assert.True(play.canContinue(Changed(s => { s.mAssist = 0; s.mGameSpd = 2; s.mEndAnim = 1; })));
			Assert.False(play.canContinue(Changed(s => s.mMode = TwoPlayers)));
			Assert.False(play.canContinue(Changed(s => s.mType = 1)));
			Assert.False(play.canContinue(Changed(s => s.mPlayer = 2)));
			Assert.False(play.canContinue(Changed(s => s.mMasuCnt = 6)));
			var save = play.getSave();
			save.mMasuCnt = 6;
			Assert.False(New(AgainstCpu).restore(save));
			play.reversiPlayEnd();
			Assert.False(play.canContinue(Changed(s => { })));
		}
	}
}
