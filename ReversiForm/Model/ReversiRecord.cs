////////////////////////////////////////////////////////////////////////////////
///	@file			ReversiRecord.cs
///	@brief			対局記録クラス
////////////////////////////////////////////////////////////////////////////////

namespace ReversiForm
{
	/// <summary>対局結果を強さごとに保持します。</summary>
	public class ReversiRecord
	{
		/// @brief 勝数配列です。
		/// @fn int[] mWin
		public int[] mWin;
		/// @brief 引分数配列です。
		/// @fn int[] mDraw
		public int[] mDraw;
		/// @brief 敗数配列です。
		/// @fn int[] mLose
		public int[] mLose;

		/// @brief 配列を使用可能な長さにします。
		/// @fn void ensure(int type)
		private void ensure(int type)
		{
			if (type < 0 || type > 3) return;
			if (mWin == null) mWin = new int[4];
			else if (mWin.Length <= type) System.Array.Resize(ref mWin, type + 1);
			if (mDraw == null) mDraw = new int[4];
			else if (mDraw.Length <= type) System.Array.Resize(ref mDraw, type + 1);
			if (mLose == null) mLose = new int[4];
			else if (mLose.Length <= type) System.Array.Resize(ref mLose, type + 1);
		}

		/// @brief 結果を加算します。
		/// @fn void add(int winner, int player, int type)
		public void add(int winner, int player, int type)
		{
			if (player == 0 || type < 0 || type > 3) return;
			ensure(type);
			if (winner == 0) mDraw[type]++;
			else if (winner == player) mWin[type]++;
			else mLose[type]++;
		}

		/// @brief 勝数を取得します。
		/// @fn int getWin(int type)
		public int getWin(int type) { return type >= 0 && type < 4 && mWin != null && type < mWin.Length ? mWin[type] : 0; }
		/// @brief 引分数を取得します。
		/// @fn int getDraw(int type)
		public int getDraw(int type) { return type >= 0 && type < 4 && mDraw != null && type < mDraw.Length ? mDraw[type] : 0; }
		/// @brief 敗数を取得します。
		/// @fn int getLose(int type)
		public int getLose(int type) { return type >= 0 && type < 4 && mLose != null && type < mLose.Length ? mLose[type] : 0; }
	}
}
