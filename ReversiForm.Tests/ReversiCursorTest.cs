using Xunit;

namespace ReversiForm.Tests
{
	/// <summary>The square chosen with the keyboard.</summary>
	public class ReversiCursorTest
	{
		private static (int, int, bool) At(ReversiCursor cursor)
		{
			return (cursor.y, cursor.x, cursor.visible);
		}

		[Fact]
		public void TheFirstKeyOnlyShowsTheCursorInTheMiddle()
		{
			var cursor = new ReversiCursor();
			Assert.False(cursor.visible);

			cursor.move(-1, 0, 8);
			Assert.Equal((4, 4, true), At(cursor));

			cursor.move(-1, 0, 8);
			Assert.Equal((3, 4, true), At(cursor));
			cursor.move(0, 1, 8);
			Assert.Equal((3, 5, true), At(cursor));
		}

		[Fact]
		public void TheCursorStopsAtTheEdges()
		{
			var cursor = new ReversiCursor();
			for (var i = 0; i < 20; i++) cursor.move(-1, 0, 6);
			for (var i = 0; i < 20; i++) cursor.move(0, -1, 6);
			Assert.Equal((0, 0, true), At(cursor));
			for (var i = 0; i < 20; i++) cursor.move(1, 0, 6);
			for (var i = 0; i < 20; i++) cursor.move(0, 1, 6);
			Assert.Equal((5, 5, true), At(cursor));
		}

		[Fact]
		public void AHiddenCursorComesBackWhereItWas()
		{
			var cursor = new ReversiCursor();
			cursor.move(0, 1, 8);
			cursor.move(0, 1, 8);
			cursor.hide();
			Assert.False(cursor.visible);

			cursor.move(0, 1, 8);
			Assert.Equal((4, 5, true), At(cursor));
		}

		[Fact]
		public void ASmallerBoardPullsTheCursorIn()
		{
			var cursor = new ReversiCursor();
			for (var i = 0; i < 40; i++) cursor.move(1, 0, 20);
			cursor.hide();

			cursor.move(0, 1, 6);
			Assert.Equal((5, 5, true), At(cursor));
		}
	}
}
