////////////////////////////////////////////////////////////////////////////////
///	@file			ReversiSave.cs
///	@brief			対局保存データ
////////////////////////////////////////////////////////////////////////////////

namespace ReversiForm
{
	/// <summary>保存した対局の設定と手順です。</summary>
	public class ReversiSave
	{
		/// @brief 対局モードです。
		/// @fn int mMode
		public int mMode;
		/// @brief CPUの強さです。
		/// @fn int mType
		public int mType;
		/// @brief 人間の色です。
		/// @fn int mPlayer
		public int mPlayer;
		/// @brief 盤面サイズです。
		/// @fn int mMasuCnt
		public int mMasuCnt;
		/// @brief 待った使用フラグです。
		/// @fn int mUndone
		public int mUndone;
		/// @brief 棋譜です。
		/// @fn string mMoves
		public string mMoves;
	}
}
