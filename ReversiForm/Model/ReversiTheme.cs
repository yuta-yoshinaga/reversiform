////////////////////////////////////////////////////////////////////////////////
///	@file			ReversiTheme.cs
///	@brief			テーマクラス
////////////////////////////////////////////////////////////////////////////////

using System.Drawing;

namespace ReversiForm
{
	/// @brief ウィンドウ表示テーマを表します。
	/// @fn class ReversiTheme
	public class ReversiTheme
	{
		/// @brief 定義済みテーマ
		/// @fn ReversiTheme[] themes
		private static readonly ReversiTheme[] themes =
		{
			new ReversiTheme("標準", Color.FromArgb(240, 240, 240), Color.Black, Color.FromArgb(253, 253, 253)),
			new ReversiTheme("ダーク", Color.FromArgb(35, 35, 35), Color.White, Color.FromArgb(55, 55, 55)),
			new ReversiTheme("セピア", Color.FromArgb(244, 232, 208), Color.FromArgb(54, 38, 20), Color.FromArgb(255, 248, 232)),
			new ReversiTheme("ネイビー", Color.FromArgb(24, 39, 62), Color.White, Color.FromArgb(39, 62, 92))
		};

		/// @brief テーマ数
		/// @fn int Count
		public static int Count { get { return themes.Length; } }
		/// @brief テーマ名
		/// @fn string name
		public string name { get; private set; }
		/// @brief ウィンドウ色
		/// @fn Color window
		public Color window { get; private set; }
		/// @brief 文字色
		/// @fn Color text
		public Color text { get; private set; }
		/// @brief ボタン色
		/// @fn Color button
		public Color button { get; private set; }

		/// @brief テーマを取得します。
		/// @fn ReversiTheme get(int id)
		public static ReversiTheme get(int id)
		{
			return id < 0 || id >= themes.Length ? themes[0] : themes[id];
		}

		/// @brief テーマを作成します。
		/// @fn ReversiTheme(string name, Color window, Color text, Color button)
		private ReversiTheme(string name, Color window, Color text, Color button)
		{
			this.name = name;
			this.window = window;
			this.text = text;
			this.button = button;
		}
	}
}
