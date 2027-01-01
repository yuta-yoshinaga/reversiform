////////////////////////////////////////////////////////////////////////////////
///	@file			FormMain.cs
///	@brief			FormMainクラス
///	@author			Yuta Yoshinaga
///	@date			2017.10.20
///	$Version:		$
///	$Revision:		$
///
/// Copyright (c) 2017 Yuta Yoshinaga. All Rights reserved.
///
/// - 本ソフトウェアの一部又は全てを無断で複写複製（コピー）することは、
///   著作権侵害にあたりますので、これを禁止します。
/// - 本製品の使用に起因する侵害または特許権その他権利の侵害に関しては
///   当社は一切その責任を負いません。
///
////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Timers;
using System.Windows.Forms;
using System.Xml.Serialization;

namespace ReversiForm
{
	////////////////////////////////////////////////////////////////////////////////
	///	@class		FormMain
	///	@brief		FormMainクラス
	///
	////////////////////////////////////////////////////////////////////////////////
	public partial class Reversi : Form
	{
		delegate void ViewMsgDlgDelegate(string title , string msg);
		delegate void DrawSingleDelegate(int y, int x, int sts, int bk, string text);
		delegate void CurColMsgDelegate(string text);
		delegate void CurStsMsgDelegate(string text);
		delegate void MovesDelegate(string text, bool canUndo);
		delegate void LastMoveDelegate(int y, int x);
		delegate void Reversi_ResizeEndDelegate(object sender, EventArgs e);

		public ReversiSetting m_AppSettings;								//!< アプリ設定
		public ReversiPlay m_ReversiPlay;									//!< リバーシ本体
		public ReversiUpdater mUpdater;									//!< 更新処理
		private static System.Timers.Timer aTimer;							//!< タイマー
		private Size oldSize;												//!< リサイズ前のサイズ
		private Button undoButton;											//!< 待ったボタン
		private TextBox movesTextBox;										//!< 棋譜
		private int[,] drawSts = new int[ReversiConst.DEF_MASU_CNT_MAX_VAL, ReversiConst.DEF_MASU_CNT_MAX_VAL];			//!< 描いたステータス
		private int[,] drawBk = new int[ReversiConst.DEF_MASU_CNT_MAX_VAL, ReversiConst.DEF_MASU_CNT_MAX_VAL];			//!< 描いた背景
		private string[,] drawText = new string[ReversiConst.DEF_MASU_CNT_MAX_VAL, ReversiConst.DEF_MASU_CNT_MAX_VAL];	//!< 描いたテキスト
		private int lastMoveY = -1;											//!< 最後に置いたコマのY座標
		private int lastMoveX = -1;											//!< 最後に置いたコマのX座標
		private ReversiRecord m_Record = new ReversiRecord();				//!< 戦績
		private List<Tuple<int, int, int>> unsavedResults = new List<Tuple<int, int, int>>();	//!< 保存できていない結果 (勝者、プレイヤー、強さ)
		private ReversiCursor keyboardCursor = new ReversiCursor();			//!< キーボードカーソル

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			コンストラクタ
		///	@fn				FormMain()
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public Reversi()
		{
			InitializeComponent();
			this.undoButton = new Button();
			this.undoButton.Text = "UNDO";
			this.undoButton.Dock = DockStyle.Fill;
			this.undoButton.Enabled = false;
			this.undoButton.Click += this.undoButton_Click;
			this.tableLayoutPanel2.ColumnCount = 3;
			this.tableLayoutPanel2.ColumnStyles.Clear();
			this.tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333F));
			this.tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333F));
			this.tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.334F));
			this.tableLayoutPanel2.Controls.Add(this.undoButton, 1, 0);
			this.tableLayoutPanel2.SetColumn(this.button2, 2);
			this.movesTextBox = new TextBox();
			this.movesTextBox.Name = "movesTextBox";
			this.movesTextBox.ReadOnly = true;
			this.movesTextBox.Multiline = false;
			this.movesTextBox.TabStop = false;
			this.Controls.Add(this.movesTextBox);
			oldSize.Width = 0;
			oldSize.Height = 0;
			// *** CenterScreen は、マウスのある画面の中央に置く *** //
			Size workingAreaSize = Screen.FromPoint(Control.MousePosition).WorkingArea.Size;
			this.Size = new Size(Math.Min(this.Width, workingAreaSize.Width), Math.Min(this.Height, workingAreaSize.Height));
			this.StartPosition = FormStartPosition.CenterScreen;

			System.IO.Directory.CreateDirectory(System.Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + "\\Y.Y Magic\\ReversiForm");
			string setPath = System.Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + "\\Y.Y Magic\\ReversiForm\\" + "AppSetting.xml";
			try
			{
				this.m_AppSettings = this.LoadSettingXml(setPath);
				if(this.m_AppSettings == null)
				{
					this.m_AppSettings = new ReversiSetting();
					this.SaveSettingXml(setPath,ref this.m_AppSettings);
				}
				this.m_ReversiPlay = new ReversiPlay();
				this.m_ReversiPlay.mSetting = this.m_AppSettings;
				this.m_ReversiPlay.viewMsgDlg = this.ViewMsgDlg;
				this.m_ReversiPlay.drawSingle = this.DrawSingle;
				this.m_ReversiPlay.curColMsg = this.CurColMsg;
				this.m_ReversiPlay.curStsMsg = this.CurStsMsg;
				this.m_ReversiPlay.moves = this.MovesMsg;
				this.m_ReversiPlay.lastMove = this.LastMoveMsg;
				this.m_ReversiPlay.gameResult = this.GameResultMsg;
				this.m_Record = this.LoadXmlFile<ReversiRecord>(this.GetDataPath("Record.xml")) ?? new ReversiRecord();
				this.applyTheme();
				this.appInit();
				ReversiSave save = this.LoadXmlFile<ReversiSave>(this.GetDataPath("Save.xml"));
				this.UpdateWindowTitle();
				// *** Taskの描画がウィンドウより先に来ないように、先に作っておく *** //
				if (!this.IsHandleCreated) this.CreateHandle();
				Task newTask = new Task(() => { if (!this.m_ReversiPlay.restore(save)) this.m_ReversiPlay.reset(); });
				newTask.Start();
			}
			catch (Exception ex)
			{
				System.Console.WriteLine("FormMain(1) : " + ex.Message);
				System.Console.WriteLine("FormMain(1) : " + ex.StackTrace);
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			設定XMLファイルロード
		///	@fn				ReversiSetting LoadSettingXml(string path)
		///	@param[in]		string path		設定XMLファイルパス
		///	@return			ReversiSettingオブジェクトインスタンス
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public ReversiSetting LoadSettingXml(string path)
		{
			ReversiSetting ret = null;
			try
			{
				// *** XMLをReversiSettingオブジェクトに読み込む *** //
				XmlSerializer serializer = new XmlSerializer(typeof(ReversiSetting));
				ret = new ReversiSetting();

				using (FileStream fsr = new FileStream(path, FileMode.Open))
				{
					// *** XMLファイルを読み込み、逆シリアル化（復元）する *** //
					ret = (ReversiSetting)serializer.Deserialize(fsr);
				}
			}
			catch (Exception ex)
			{
				System.Console.WriteLine("LoadSettingXml() : " + ex.Message);
				System.Console.WriteLine("LoadSettingXml() : " + ex.StackTrace);
				ret = null;
			}
			return ret;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			設定XMLファイルセーブ
		///	@fn				int SaveSettingXml(string path,ReversiSetting appSet)
		///	@param[in]		string path			設定XMLファイルパス
		///	@param[out]		ReversiSetting appSet	設定XMLファイルオブジェクト
		///	@return			0 : 成功 それ以外 : 失敗
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public int SaveSettingXml(string path,ref ReversiSetting appSet)
		{
			int ret = 0;
			try
			{
				// *** XMLをReversiSettingオブジェクトに読み込む *** //
				XmlSerializer serializer = new XmlSerializer(typeof(ReversiSetting));

				// *** カレントディレクトリに"AppSetting.xml"というファイルで書き出す *** //
				using (FileStream fsw = new FileStream(path, FileMode.Create))
				{
					// *** オブジェクトをシリアル化してXMLファイルに書き込む *** //
					serializer.Serialize(fsw, appSet);
				}
			}
			catch (Exception exl)
			{
				System.Console.WriteLine("SaveSettingXml() : " + exl.Message);
				System.Console.WriteLine("SaveSettingXml() : " + exl.StackTrace);
				ret = -1;
			}
			return ret;
		}

		/// @brief アプリデータファイルのパスを取得します。
		/// @fn string GetDataPath(string name)
		internal string GetDataPath(string name)
		{
			return System.Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + "\\Y.Y Magic\\ReversiForm\\" + name;
		}

		/// @brief XMLファイルを読み込みます。
		/// @fn T LoadXmlFile<T>(string path)
		private T LoadXmlFile<T>(string path) where T : class
		{
			if (!File.Exists(path)) return null;
			try
			{
				using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
				{
					return (T)new XmlSerializer(typeof(T)).Deserialize(stream);
				}
			}
			catch (Exception ex)
			{
				// *** 壊れたファイルは無いものとして扱う *** //
				System.Console.WriteLine("LoadXmlFile() : " + ex.Message);
				return null;
			}
		}

		/// @brief XMLファイルを保存します。書きかけで終わっても、前のファイルが残ります。
		/// @fn bool SaveXmlFile<T>(string path, T value)
		/// @return 保存が成功したかどうか
		private bool SaveXmlFile<T>(string path, T value)
		{
			string temp = path + ".tmp";
			try
			{
				using (FileStream stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
				{
					new XmlSerializer(typeof(T)).Serialize(stream, value);
				}
				if (File.Exists(path)) File.Replace(temp, path, null);
				else File.Move(temp, path);
				return true;
			}
			catch (Exception ex)
			{
				System.Console.WriteLine("SaveXmlFile() : " + ex.Message);
				return false;
			}
		}

		/// @brief 対局の続きを保存します。続きが無ければファイルを消します。
		/// @fn void SaveGame()
		private void SaveGame()
		{
			ReversiSave save = this.m_ReversiPlay.getSave();
			if (save != null)
			{
				this.SaveXmlFile(this.GetDataPath("Save.xml"), save);
				return;
			}
			try
			{
				File.Delete(this.GetDataPath("Save.xml"));
			}
			catch (Exception ex)
			{
				System.Console.WriteLine("SaveGame() : " + ex.Message);
			}
		}

		/// @brief 対局結果を戦績に加えてタイトルを更新します。
		/// @fn void GameResultMsg(int winner, int player, int level)
		private void GameResultMsg(int winner, int player, int level)
		{
			this.SaveGame();
			if (player == 0) return;
			this.unsavedResults.Add(Tuple.Create(winner, player, level));
			// *** 別の窓が加えた結果を消さないように、読み直してから加える *** //
			// 保存失敗分を次の機会に再試行する。
			ReversiRecord record = this.LoadXmlFile<ReversiRecord>(this.GetDataPath("Record.xml"));
			if (record != null)
			{
				foreach (Tuple<int, int, int> result in this.unsavedResults) record.add(result.Item1, result.Item2, result.Item3);
				this.m_Record = record;
			}
			else this.m_Record.add(winner, player, level);
			if (this.SaveXmlFile(this.GetDataPath("Record.xml"), this.m_Record)) this.unsavedResults.Clear();
			Invoke(new Action(this.UpdateWindowTitle));
		}

		/// @brief 現在の戦績をタイトルに表示します。
		/// @fn void UpdateWindowTitle()
		private void UpdateWindowTitle()
		{
			string[] names = { "弱い", "普通", "強い", "やや強い" };
			int type = this.m_AppSettings.mType;
			string title = "Reversi";
			if (this.m_AppSettings.mMode == ReversiConst.DEF_MODE_ONE && type >= 0 && type < names.Length)
			{
				title += " - " + names[type] + " " + this.m_Record.getWin(type) + "勝 " + this.m_Record.getDraw(type) + "分 " + this.m_Record.getLose(type) + "敗";
			}
			this.Text = title;
		}

		/// @brief 更新のダウンロード状況をタイトルに表示します。
		/// @fn void ShowUpdateProgress(double value)
		public void ShowUpdateProgress(double value)
		{
			if (this.InvokeRequired)
			{
				this.BeginInvoke(new Action<double>(this.ShowUpdateProgress), value);
				return;
			}
			if (value < 0) this.UpdateWindowTitle();
			else this.Text = "Reversi - 更新をダウンロード中 " + (int)Math.Floor(value * 100) + "%";
		}

		/// @brief 設定テーマをウィンドウ部品に反映します。
		/// @fn void applyTheme()
		private void applyTheme()
		{
			ReversiTheme theme = ReversiTheme.get(this.m_AppSettings.mTheme);
			this.BackColor = theme.window;
			this.label1.ForeColor = theme.text;
			this.label2.ForeColor = theme.text;
			Button[] buttons = { this.button1, this.button2, this.undoButton };
			foreach (Button button in buttons)
			{
				button.ForeColor = theme.text;
				button.BackColor = theme.button;
				button.UseVisualStyleBackColor = this.m_AppSettings.mTheme == 0;
			}
			this.movesTextBox.BackColor = theme.button;
			this.movesTextBox.ForeColor = theme.text;
		}

		/// @brief キーボード操作を処理します。
		/// @fn bool ProcessCmdKey(ref Message msg, Keys keyData)
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			Keys key = keyData & Keys.KeyCode;
			if (key == Keys.Tab)
			{
				this.HideKeyboardCursor();
				return base.ProcessCmdKey(ref msg, keyData);
			}
			if (key == Keys.Escape)
			{
				this.HideKeyboardCursor();
				return true;
			}
			if (key == Keys.Z && (keyData & Keys.Control) == Keys.Control && this.undoButton.Enabled)
			{
				this.undoButton.PerformClick();
				return true;
			}
			if (key == Keys.F2)
			{
				this.button1.PerformClick();
				return true;
			}
			if (this.movesTextBox.Focused) return base.ProcessCmdKey(ref msg, keyData);
			if (key == Keys.Up || key == Keys.Down || key == Keys.Left || key == Keys.Right)
			{
				int dy = key == Keys.Up ? -1 : key == Keys.Down ? 1 : 0;
				int dx = key == Keys.Left ? -1 : key == Keys.Right ? 1 : 0;
				this.MoveKeyboardCursor(dy, dx);
				return true;
			}
			if (this.keyboardCursor.visible && (key == Keys.Enter || key == Keys.Space))
			{
				this.PlaySquare(this.keyboardCursor.y, this.keyboardCursor.x);
				return true;
			}
			return base.ProcessCmdKey(ref msg, keyData);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			アプリ初期化
		///	@fn				void appInit()
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void appInit()
		{
			int margin = 45;
			int contentWidth = Math.Max(0, this.ClientSize.Width - margin * 2);
			// *** 画面が低くてもボタンが隠れないように、下から順に置く *** //
			int bottom = this.ClientSize.Height - 12;
			this.tableLayoutPanel2.Width = contentWidth;
			this.tableLayoutPanel2.Left = margin;
			this.tableLayoutPanel2.Top = bottom - this.tableLayoutPanel2.Height;
			bottom = this.tableLayoutPanel2.Top - 4;
			this.movesTextBox.Width = contentWidth;
			this.movesTextBox.Left = margin;
			this.movesTextBox.Height = this.movesTextBox.PreferredHeight;
			this.movesTextBox.Top = bottom - this.movesTextBox.Height;
			bottom = this.movesTextBox.Top - 4;
			this.label2.Width = contentWidth;
			this.label2.Left = margin;
			this.label2.Top = bottom - this.label2.Height;
			bottom = this.label2.Top - 4;
			this.label1.Width = contentWidth;
			this.label1.Left = margin;
			this.label1.Top = bottom - this.label1.Height;
			bottom = this.label1.Top - 12;
			int refSize = Math.Min(contentWidth, bottom - margin);
			if (refSize < 0) refSize = 0;
			refSize = (int)Math.Floor((double)refSize / this.m_AppSettings.mMasuCnt) * this.m_AppSettings.mMasuCnt;
			this.tableLayoutPanel1.Top = margin;
			this.tableLayoutPanel1.Left = (this.ClientSize.Width - refSize) / 2;
			this.tableLayoutPanel1.Height = refSize;
			this.tableLayoutPanel1.Width = refSize;
			Size tblSize = this.tableLayoutPanel1.Size;
			Size curSize = tblSize;
			float cellSizeAll = (float)curSize.Height;
			if (curSize.Width < cellSizeAll) cellSizeAll = (float)curSize.Width;
			float cellSize = cellSizeAll / (float)this.m_AppSettings.mMasuCnt;
			float per = cellSize / cellSizeAll * 100F;
			this.tableLayoutPanel1.Visible = false;
			for (int i = 0; i < ReversiConst.DEF_MASU_CNT_MAX_VAL;i++)
			{
				for (int j = 0; j < ReversiConst.DEF_MASU_CNT_MAX_VAL;j++)
				{
					int curIdx = (i * ReversiConst.DEF_MASU_CNT_MAX_VAL) + j + 1;
					string curIdxStr = "pictureBox" + curIdx.ToString();
					Control c = this.tableLayoutPanel1.Controls[curIdxStr];
					if (c != null)
					{
						if( i < this.m_AppSettings.mMasuCnt && j < this.m_AppSettings.mMasuCnt)
						{
							c.Visible = true;
						}
						else
						{
							c.Visible = false;
						}
					}
					// *** テーブルの列サイズを調整 *** //
					if(j < this.m_AppSettings.mMasuCnt)
					{
						this.tableLayoutPanel1.ColumnStyles[j] = new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, cellSize);
					}
					else
					{
						this.tableLayoutPanel1.ColumnStyles[j] = new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 0F);
					}
				}
				// *** テーブルの行サイズを調整 *** //
				if(i < this.m_AppSettings.mMasuCnt)
				{
					this.tableLayoutPanel1.RowStyles[i] = new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, cellSize);
				}
				else
				{
					this.tableLayoutPanel1.RowStyles[i] = new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 0F);
				}
			}
			this.tableLayoutPanel1.Visible = true;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			メッセージダイアログ
		///	@fn				void ViewMsgDlg(string title , string msg)
		///	@param[in]		string title	タイトル
		///	@param[in]		string msg		メッセージ
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void ViewMsgDlg(string title , string msg)
		{
			Invoke(new ViewMsgDlgDelegate(ViewMsgDlgLocal), title, msg);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			メッセージダイアログ
		///	@fn				void ViewMsgDlgLocal(string title , string msg)
		///	@param[in]		string title	タイトル
		///	@param[in]		string msg		メッセージ
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void ViewMsgDlgLocal(string title , string msg)
		{
			Form owner = this.OwnedForms.Where(form => form.Visible).LastOrDefault();
			if (owner == null) owner = this;
			MessageBox.Show(owner, msg, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			1マス描画
		///	@fn				void DrawSingle(int y, int x, int sts, int bk, string text)
		///	@param[in]		int y		Y座標
		///	@param[in]		int x		X座標
		///	@param[in]		int sts		ステータス
		///	@param[in]		int bk		背景
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void DrawSingle(int y, int x, int sts, int bk, string text)
		{
			Invoke(new DrawSingleDelegate(DrawSingleLocal), y, x, sts, bk, text);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			1マス描画
		///	@fn				void DrawSingleLocal(int y, int x, int sts, int bk, string text)
		///	@param[in]		int y		Y座標
		///	@param[in]		int x		X座標
		///	@param[in]		int sts		ステータス
		///	@param[in]		int bk		背景
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void DrawSingleLocal(int y, int x, int sts, int bk, string text)
		{
			if (y < 0 || x < 0 || y >= ReversiConst.DEF_MASU_CNT_MAX_VAL || x >= ReversiConst.DEF_MASU_CNT_MAX_VAL) return;
			this.drawSts[y, x] = sts;
			this.drawBk[y, x] = bk;
			this.drawText[y, x] = text;
			this.DrawSingleRaw(y, x, sts, bk, text);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			コマ描画本体
		///	@fn				void DrawSingleRaw(int y, int x, int sts, int bk, string text)
		///	@param[in]		int y			Y座標
		///	@param[in]		int x			X座標
		///	@param[in]		int sts		ステータス
		///	@param[in]		int bk			背景
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void DrawSingleRaw(int y, int x, int sts, int bk, string text)
		{
			PictureBox curPict = (PictureBox) this.tableLayoutPanel1.GetControlFromPosition(x,y);
			// *** 最小化すると大きさが 0 になる *** //
			if(curPict != null && curPict.Width > 0 && curPict.Height > 0)
			{
				// 描画先とするImageオブジェクトを作成する
				Bitmap canvas = new Bitmap(curPict.Width, curPict.Height);
				// ImageオブジェクトのGraphicsオブジェクトを作成する
				Graphics g = Graphics.FromImage(canvas);
				g.SmoothingMode = SmoothingMode.HighQuality;
				Pen curPen1 = new Pen(m_AppSettings.mBorderColor,2);
				// Brushオブジェクトの作成
				SolidBrush curBru1 = null;
				SolidBrush curBru2 = null;
				SolidBrush curBru3 = null;
				Color curBkColor = m_AppSettings.mBackGroundColor;
				byte tmpA = curBkColor.A;
				byte tmpR = curBkColor.R;
				byte tmpG = curBkColor.G;
				byte tmpB = curBkColor.B;
				Color curBkColorRev;

				if (bk == 1) {
					// *** cell_back_blue *** //
					tmpG -= 127;
					if (tmpG < 0) tmpG += 255;
					tmpB += 255;
					if (255 < tmpB) tmpB -= 255;
					curBkColor = Color.FromArgb(tmpA, tmpR, tmpG, tmpB);
				}
				else if (bk == 2) {
					// *** cell_back_red *** //
					tmpR += 255;
					if(255 < tmpR) tmpR -= 255;
					tmpG -= 127;
					if(tmpG < 0) tmpG += 255;
					tmpB -= 127;
					if(tmpB < 0) tmpB += 255;
					curBkColor = Color.FromArgb(tmpA, tmpR, tmpG, tmpB);
			    } else if (bk == 3) {
					// *** cell_back_magenta *** //
					tmpR += 255;
					if(255 < tmpR) tmpR -= 255;
					tmpB += 255;
					if(255 < tmpB) tmpB -= 255;
					curBkColor = Color.FromArgb(tmpA, tmpR, tmpG, tmpB);
			    } else {
					// *** cell_back_green *** //
					curBkColor = Color.FromArgb(tmpA, tmpR, tmpG, tmpB);
			    }
				curBru1 = new SolidBrush(curBkColor);
				HslColor workCol = HslColor.FromRgb(curBkColor);
				float h = workCol.H + 180F;
				if (359F < h) h -= 360F;
				curBkColorRev = HslColor.ToRgb(new HslColor(h, workCol.S, workCol.L));
				curBru3 = new SolidBrush(curBkColorRev);

				if (sts == ReversiConst.REVERSI_STS_NONE)
				{
				}
				else if (sts == ReversiConst.REVERSI_STS_BLACK)
				{
					curBru2 = new SolidBrush(m_AppSettings.mPlayerColor1);
				}
				else if (sts == ReversiConst.REVERSI_STS_WHITE)
				{
					curBru2 = new SolidBrush(m_AppSettings.mPlayerColor2);
				}

				// 位置(x, y)にWidth x Heightの四角を描く
				g.FillRectangle(curBru1, 0, 0, curPict.Width, curPict.Height);
				// 位置(x, y)にWidth x Heightの四角を描く
				g.DrawRectangle(curPen1, 0, 0, curPict.Width, curPict.Height);
				// 先に描いた四角に内接する楕円を黒で描く
				if(curBru2 != null) g.FillEllipse(curBru2, 2, 2, curPict.Width - 4, curPict.Height - 4);
				if (y == this.lastMoveY && x == this.lastMoveX && sts != ReversiConst.REVERSI_STS_NONE)
				{
					int markSize = Math.Max(2, Math.Min(curPict.Width, curPict.Height) / 4);
					int markX = (curPict.Width - markSize) / 2;
					int markY = (curPict.Height - markSize) / 2;
					using (SolidBrush markBrush = new SolidBrush(Color.DarkOrange)) g.FillEllipse(markBrush, markX, markY, markSize, markSize);
					using (Pen markPen = new Pen(Color.White, 1F)) g.DrawEllipse(markPen, markX, markY, markSize, markSize);
				}

				if (text != null && text.Length != 0 && text != "0")
				{
					// フォントオブジェクトの作成
					int fntSize = curPict.Width;
					if(curPict.Height < fntSize) fntSize = curPict.Height;
					fntSize = (int)((double)fntSize * 0.75);
					fntSize /= text.Length;
					if (fntSize < 8) fntSize = 8;
					Font fnt = new Font("MS UI Gothic", fntSize);
					Rectangle rect1 = new Rectangle(0, 0, curPict.Width, curPict.Height);
					StringFormat stringFormat = new StringFormat();
					stringFormat.Alignment = StringAlignment.Center;
					stringFormat.LineAlignment = StringAlignment.Center;
					g.DrawString(text, fnt, curBru3, rect1, stringFormat);
					//リソースを解放する
					fnt.Dispose();
					stringFormat.Dispose();
				}
				if (this.keyboardCursor.visible && y == this.keyboardCursor.y && x == this.keyboardCursor.x)
				{
					using (Pen cursorPen = new Pen(Color.Orange, 3F)) g.DrawRectangle(cursorPen, 2, 2, curPict.Width - 5, curPict.Height - 5);
				}
				// リソースを解放する
				g.Dispose();
				curPen1.Dispose();
				curBru1.Dispose();
				if(curBru2 != null) curBru2.Dispose();
				curBru3.Dispose();
				// curPictに表示する
				Image oldImage = curPict.Image;
				curPict.Image = canvas;
				// 前の画像を解放する
				if(oldImage != null) oldImage.Dispose();
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			現在の色メッセージ
		///	@fn				void CurColMsg(string text)
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void CurColMsg(string text)
		{
			Invoke(new CurColMsgDelegate(CurColMsgLocal), text);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			現在の色メッセージ
		///	@fn				void CurColMsgLocal(string text)
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void CurColMsgLocal(string text)
		{
			this.label1.Text = text;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			現在のステータスメッセージ
		///	@fn				void CurStsMsg(string text)
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void CurStsMsg(string text)
		{
			Invoke(new CurStsMsgDelegate(CurStsMsgLocal), text);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			現在のステータスメッセージ
		///	@fn				void CurStsMsgLocal(string text)
		///	@param[in]		string text	テキスト
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void CurStsMsgLocal(string text)
		{
			this.label2.Text = text;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			マスクリック
		///	@fn				void pictureBox_Click(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void pictureBox_Click(object sender, EventArgs e)
		{
			TableLayoutPanelCellPosition pos = this.tableLayoutPanel1.GetCellPosition((Control)sender);

			this.HideKeyboardCursor();
			this.PlaySquare(pos.Row, pos.Column);
		}

		/// @brief 指定したマスをクリックと同じ処理で打ちます。
		/// @fn void PlaySquare(int y, int x)
		private void PlaySquare(int y, int x)
		{
			Console.WriteLine("click y=" + y + " x=" + x);
			Task newTask = new Task(() => { this.m_ReversiPlay.reversiPlay(y, x); });
			newTask.Start();
		}

		/// @brief カーソル位置を移動して描画します。
		/// @fn void MoveKeyboardCursor(int dy, int dx)
		private void MoveKeyboardCursor(int dy, int dx)
		{
			int oldY = this.keyboardCursor.y;
			int oldX = this.keyboardCursor.x;
			bool wasVisible = this.keyboardCursor.visible;
			this.keyboardCursor.move(dy, dx, this.m_AppSettings.mMasuCnt);
			if (wasVisible) this.DrawSingleRaw(oldY, oldX, this.drawSts[oldY, oldX], this.drawBk[oldY, oldX], this.drawText[oldY, oldX]);
			this.DrawSingleRaw(this.keyboardCursor.y, this.keyboardCursor.x, this.drawSts[this.keyboardCursor.y, this.keyboardCursor.x], this.drawBk[this.keyboardCursor.y, this.keyboardCursor.x], this.drawText[this.keyboardCursor.y, this.keyboardCursor.x]);
		}

		/// @brief キーボードカーソルを隠して再描画します。
		/// @fn void HideKeyboardCursor()
		private void HideKeyboardCursor()
		{
			if (!this.keyboardCursor.visible) return;
			int y = this.keyboardCursor.y;
			int x = this.keyboardCursor.x;
			this.keyboardCursor.hide();
			this.DrawSingleRaw(y, x, this.drawSts[y, x], this.drawBk[y, x], this.drawText[y, x]);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リセットクリック
		///	@fn				void button1_Click(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void button1_Click(object sender, EventArgs e)
		{
			this.appInit();
			Task newTask = new Task( () => { this.m_ReversiPlay.reset(); } );
			newTask.Start();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			セッティングクリック
		///	@fn				void button2_Click(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void button2_Click(object sender, EventArgs e)
		{
			this.HideKeyboardCursor();
			System.IO.Directory.CreateDirectory(System.Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + "\\Y.Y Magic\\ReversiForm");
			string setPath = System.Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + "\\Y.Y Magic\\ReversiForm\\" + "AppSetting.xml";

			SettingForm form = new SettingForm(this.m_AppSettings.Clone(), this.mUpdater);
			// *** オーナーウィンドウにthisを指定する *** //
			DialogResult result = form.ShowDialog(this);
			if (result != DialogResult.OK)
			{
				form.Dispose();
				return;
			}

			this.m_AppSettings = form.mSetting;
			this.applyTheme();
			SaveSettingXml(setPath,ref this.m_AppSettings);

			// *** フォームが必要なくなったところで、Disposeを呼び出す *** //
			form.Dispose();
			// *** ルールが変わらなければ、対局を続ける *** //
			this.m_ReversiPlay.mNextSetting = this.m_AppSettings;
			this.UpdateWindowTitle();
			this.appInit();
			Task newTask = new Task(() => { this.m_ReversiPlay.applyNextSetting(); });
			newTask.Start();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リサイズイベント
		///	@fn				void Reversi_Resize(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void Reversi_Resize(object sender, EventArgs e)
		{
			System.Console.WriteLine("Reversi_Resize() : ");

			// Create a timer with a 0.1 second interval.
			double interval = 100.0;
			if(aTimer != null)
			{
				// *** タイマーキャンセル *** //
				aTimer.Enabled = false;
			}
			aTimer = new System.Timers.Timer(interval);
			// Hook up the event handler for the Elapsed event.
			aTimer.Elapsed += new ElapsedEventHandler(OnTimedEvent);
			// Only raise the event the first time Interval elapses.
			aTimer.AutoReset = false;
			aTimer.Enabled = true;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リサイズ終了イベント
		///	@fn				void Reversi_Resize(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void Reversi_ResizeEnd(object sender, EventArgs e)
		{
			// *** リサイズ終了後、再描画とレイアウトロジックを実行する *** //
			System.Console.WriteLine("Reversi_ResizeEnd() : ");
			this.Invalidate();
			this.PerformLayout();

			Size curSize = this.Size;
			if(oldSize.Width != curSize.Width || oldSize.Height != curSize.Height)
			{
				// *** ちらつき防止のためウィンドウサイズ変更されたときのみ再描画 *** //
				oldSize.Width = curSize.Width;
				oldSize.Height = curSize.Height;
				this.appInit();
				Task newTask = new Task( () => { this.m_ReversiPlay.drawUpdateForcibly(this.m_AppSettings.mAssist); } );
				newTask.Start();
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			棋譜表示
		///	@fn				void MovesMsg(string text, bool canUndo)
		///	@param[in]		string text	棋譜
		///	@param[in]		bool canUndo	待ったできるか
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void MovesMsg(string text, bool canUndo)
		{
			this.SaveGame();
			Invoke(new MovesDelegate(this.MovesMsgLocal), text, canUndo);
		}

		private void MovesMsgLocal(string text, bool canUndo)
		{
			this.movesTextBox.Text = text;
			this.movesTextBox.SelectionStart = this.movesTextBox.TextLength;
			this.movesTextBox.ScrollToCaret();
			this.undoButton.Enabled = canUndo;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			最後に置いたコマの印の表示
		///	@fn				void LastMoveMsg(int y, int x)
		///	@param[in]		int y			Y座標 -1 : 無し
		///	@param[in]		int x			X座標 -1 : 無し
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void LastMoveMsg(int y, int x)
		{
			Invoke(new LastMoveDelegate(this.LastMoveMsgLocal), y, x);
		}

		private void LastMoveMsgLocal(int y, int x)
		{
			int oldY = this.lastMoveY;
			int oldX = this.lastMoveX;
			this.lastMoveY = y;
			this.lastMoveX = x;
			if (oldY >= 0 && oldX >= 0) this.DrawSingleRaw(oldY, oldX, this.drawSts[oldY, oldX], this.drawBk[oldY, oldX], this.drawText[oldY, oldX]);
			if (y >= 0 && x >= 0) this.DrawSingleRaw(y, x, this.drawSts[y, x], this.drawBk[y, x], this.drawText[y, x]);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			待ったボタンクリック
		///	@fn				void undoButton_Click(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void undoButton_Click(object sender, EventArgs e)
		{
			Task newTask = new Task(() => { this.m_ReversiPlay.undo(); });
			newTask.Start();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			タイマーイベント
		///	@fn				void OnTimedEvent(object source, ElapsedEventArgs e)
		///	@param[in]		object source
		///	@param[in]		ElapsedEventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void OnTimedEvent(object source, ElapsedEventArgs e)
		{
			Invoke(new Reversi_ResizeEndDelegate(this.Reversi_ResizeEnd), source, e);
		}
	}
}
