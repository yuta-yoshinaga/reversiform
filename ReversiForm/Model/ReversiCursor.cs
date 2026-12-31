////////////////////////////////////////////////////////////////////////////////
///	@file			ReversiCursor.cs
///	@brief			キーボードカーソルクラス
////////////////////////////////////////////////////////////////////////////////

namespace ReversiForm
{
	/// @brief キーボードカーソルを表します。
	/// @fn class ReversiCursor
	public class ReversiCursor
	{
		/// @brief カーソルのY座標
		/// @fn int y
		public int y { get; private set; }
		/// @brief カーソルのX座標
		/// @fn int x
		public int x { get; private set; }
		/// @brief カーソルの表示状態
		/// @fn bool visible
		public bool visible { get; private set; }

		private bool placed;		//!< 一度でも表示したか

		/// @brief カーソルを移動します。隠れていれば、動かさずに表示します。
		/// @fn void move(int dy, int dx, int size)
		public void move(int dy, int dx, int size)
		{
			if (size <= 0) return;
			if (!visible)
			{
				// *** 初めは真ん中、次からは隠した場所に出す *** //
				if (!placed) y = x = size / 2;
				placed = true;
				visible = true;
				dy = dx = 0;
			}
			y = System.Math.Max(0, System.Math.Min(size - 1, y + dy));
			x = System.Math.Max(0, System.Math.Min(size - 1, x + dx));
		}

		/// @brief カーソルを隠します。
		/// @fn void hide()
		public void hide()
		{
			visible = false;
		}
	}
}
