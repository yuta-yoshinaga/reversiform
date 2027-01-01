////////////////////////////////////////////////////////////////////////////////
///	@file			SettingForm.cs
///	@brief			SettingFormクラス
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
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ReversiForm
{
	////////////////////////////////////////////////////////////////////////////////
	///	@class		SettingForm
	///	@brief		SettingFormクラス
	///
	////////////////////////////////////////////////////////////////////////////////
	public partial class SettingForm : Form
	{
		#region メンバ変数
		private ReversiSetting _mSetting;						//!< リバーシ設定クラス
		private RadioButton _radioButtonTypeFair;				//!< やや強いCPUの選択肢
		private GroupBox themeGroupBox;							//!< テーマ選択グループ
		private ComboBox themeComboBox;							//!< テーマ選択
		private ReversiUpdater updater;					//!< 更新処理
		private GroupBox groupBoxUpdate;				//!< 更新設定グループ
		private CheckBox checkBoxUpdateAuto;		//!< 起動時の更新確認
		private Button buttonUpdateCheck;			//!< 即時更新確認ボタン
		#endregion

		#region プロパティ
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public ReversiSetting mSetting
		{
			get { return _mSetting; }
			set { _mSetting = value; }
		}
		#endregion

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			コンストラクタ
		///	@fn				SettingForm(ReversiSetting mSetting)
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public SettingForm(ReversiSetting mSetting, ReversiUpdater updater = null)
		{
			InitializeComponent();
			this.configureTypeControls();
			this.mSetting = mSetting;
			this.updater = updater;
			this.configureThemeControls();
			this.configureUpdateControls();
			this.reflectSettingForm();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			更新設定の選択肢を配置します
		///	@fn				void configureUpdateControls()
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		private void configureUpdateControls()
		{
			this.groupBoxUpdate = new GroupBox { Name = "groupBoxUpdate", Text = "更新", Location = new Point(this.labelBorderColor.Right + 12, this.labelBorderColor.Top - 4), Size = new Size(Math.Max(150, this.groupBoxPlayer.Right - (this.labelBorderColor.Right + 12)), 72) };
			this.checkBoxUpdateAuto = new CheckBox { Name = "checkBoxUpdateAuto", Text = "起動時に確認する", AutoSize = true, Location = new Point(10, 16) };
			this.buttonUpdateCheck = new Button { Name = "buttonUpdateCheck", Text = "今すぐ確認", Location = new Point(10, 39), Size = new Size(116, 25) };
			this.buttonUpdateCheck.Click += async (sender, e) =>
			{
				if (this.updater == null) return;
				this.buttonUpdateCheck.Enabled = false;
				try { await this.updater.checkAsync(true); }
				finally { if (!this.IsDisposed) this.buttonUpdateCheck.Enabled = true; }
			};
			this.groupBoxUpdate.Controls.Add(this.checkBoxUpdateAuto);
			this.groupBoxUpdate.Controls.Add(this.buttonUpdateCheck);
			this.Controls.Add(this.groupBoxUpdate);
			this.ClientSize = new Size(Math.Max(this.ClientSize.Width, this.groupBoxUpdate.Right + 12), this.ClientSize.Height);
			this.groupBoxUpdate.Enabled = this.updater != null;
			this.checkBoxUpdateAuto.Checked = this.updater == null || this.updater.getAuto();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			テーマの選択肢を配置します
		///	@fn				void configureThemeControls()
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		private void configureThemeControls()
		{
			this.themeGroupBox = new GroupBox();
			this.themeGroupBox.Text = "テーマ";
			this.themeGroupBox.Location = new Point(this.groupBoxEndAnim.Left, this.groupBoxMasuCntMenu.Top);
			this.themeGroupBox.Size = new Size(this.groupBoxEndAnim.Width, this.groupBoxMasuCntMenu.Height);
			this.themeComboBox = new ComboBox();
			this.themeComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
			this.themeComboBox.Location = new Point(8, 18);
			this.themeComboBox.Width = Math.Max(60, this.themeGroupBox.ClientSize.Width - 16);
			for (int i = 0; i < ReversiTheme.Count; i++) this.themeComboBox.Items.Add(ReversiTheme.get(i).name);
			this.themeGroupBox.Controls.Add(this.themeComboBox);
			this.Controls.Add(this.themeGroupBox);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			CPU強さの選択肢を配置します
		///	@fn				void configureTypeControls()
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		private void configureTypeControls()
		{
			this._radioButtonTypeFair = new RadioButton();
			this._radioButtonTypeFair.AutoSize = true;
			this._radioButtonTypeFair.Text = "やや強い";
			this._radioButtonTypeFair.UseVisualStyleBackColor = true;
			this._radioButtonTypeFair.TabIndex = this.radioButtonType2.TabIndex + 1;
			this._radioButtonTypeFair.Font = this.radioButtonType2.Font;
			this._radioButtonTypeFair.Location = new Point(this.radioButtonType2.Right + 6, this.radioButtonType2.Top);
			this.groupBoxType.Controls.Add(this._radioButtonTypeFair);
			this.radioButtonType3.Location = new Point(this._radioButtonTypeFair.Left + this._radioButtonTypeFair.PreferredSize.Width + 6, this.radioButtonType3.Top);
			this.groupBoxType.Width = this.radioButtonType3.Right + 10;
			this.groupBoxType.Location = new Point(this.groupBoxMode.Right + 10, this.groupBoxMode.Top);
			this.groupBoxPlayer.Location = new Point(this.groupBoxType.Right + 10, this.groupBoxType.Top);
			this.ClientSize = new Size(Math.Max(this.ClientSize.Width, this.groupBoxPlayer.Right + 12), this.ClientSize.Height);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			フォームに設定を反映
		///	@fn				void reflectSettingForm()
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void reflectSettingForm()
		{
			// *** 現在のモード *** //
			if(mSetting.mMode == ReversiConst.DEF_MODE_ONE)
			{
				radioButtonMode1.Checked = true;
				radioButtonMode2.Checked = false;
			}
			else
			{
				radioButtonMode1.Checked = false;
				radioButtonMode2.Checked = true;
			}
			// *** 現在のタイプ *** //
			radioButtonType1.Checked = mSetting.mType == ReversiConst.DEF_TYPE_EASY;
			radioButtonType2.Checked = mSetting.mType == ReversiConst.DEF_TYPE_NOR;
			this._radioButtonTypeFair.Checked = mSetting.mType == ReversiConst.DEF_TYPE_FAIR;
			radioButtonType3.Checked = mSetting.mType == ReversiConst.DEF_TYPE_HARD;
			// *** プレイヤーの色 *** //
			if(mSetting.mPlayer == ReversiConst.REVERSI_STS_BLACK)
			{
				radioButtonPlayer1.Checked = true;
				radioButtonPlayer2.Checked = false;
			}
			else
			{
				radioButtonPlayer1.Checked = false;
				radioButtonPlayer2.Checked = true;
			}
			// *** アシスト *** //
			if(mSetting.mAssist == ReversiConst.DEF_ASSIST_OFF)
			{
				radioButtonAssist1.Checked = true;
				radioButtonAssist2.Checked = false;
			}
			else
			{
				radioButtonAssist1.Checked = false;
				radioButtonAssist2.Checked = true;
			}
			// *** ゲームスピード *** //
			if(mSetting.mGameSpd == ReversiConst.DEF_GAME_SPD_FAST)
			{
				radioButtonGameSpd1.Checked = true;
				radioButtonGameSpd2.Checked = false;
				radioButtonGameSpd3.Checked = false;
			}
			else if(mSetting.mGameSpd == ReversiConst.DEF_GAME_SPD_MID)
			{
				radioButtonGameSpd1.Checked = false;
				radioButtonGameSpd2.Checked = true;
				radioButtonGameSpd3.Checked = false;
			}
			else
			{
				radioButtonGameSpd1.Checked = false;
				radioButtonGameSpd2.Checked = false;
				radioButtonGameSpd3.Checked = true;
			}
			// *** ゲーム終了アニメーション *** //
			if(mSetting.mEndAnim == ReversiConst.DEF_END_ANIM_OFF)
			{
				radioButtonEndAnim1.Checked = true;
				radioButtonEndAnim2.Checked = false;
			}
			else
			{
				radioButtonEndAnim1.Checked = false;
				radioButtonEndAnim2.Checked = true;
			}
			// *** マスの数 *** //
			if(mSetting.mMasuCntMenu == ReversiConst.DEF_MASU_CNT_6)
			{
				radioButtonMasuCntMenu1.Checked = true;
				radioButtonMasuCntMenu2.Checked = false;
				radioButtonMasuCntMenu3.Checked = false;
				radioButtonMasuCntMenu4.Checked = false;
				radioButtonMasuCntMenu5.Checked = false;
				radioButtonMasuCntMenu6.Checked = false;
				radioButtonMasuCntMenu7.Checked = false;
				radioButtonMasuCntMenu8.Checked = false;
			}
			else if(mSetting.mMasuCntMenu == ReversiConst.DEF_MASU_CNT_8)
			{
				radioButtonMasuCntMenu1.Checked = false;
				radioButtonMasuCntMenu2.Checked = true;
				radioButtonMasuCntMenu3.Checked = false;
				radioButtonMasuCntMenu4.Checked = false;
				radioButtonMasuCntMenu5.Checked = false;
				radioButtonMasuCntMenu6.Checked = false;
				radioButtonMasuCntMenu7.Checked = false;
				radioButtonMasuCntMenu8.Checked = false;
			}
			else if(mSetting.mMasuCntMenu == ReversiConst.DEF_MASU_CNT_10)
			{
				radioButtonMasuCntMenu1.Checked = false;
				radioButtonMasuCntMenu2.Checked = false;
				radioButtonMasuCntMenu3.Checked = true;
				radioButtonMasuCntMenu4.Checked = false;
				radioButtonMasuCntMenu5.Checked = false;
				radioButtonMasuCntMenu6.Checked = false;
				radioButtonMasuCntMenu7.Checked = false;
				radioButtonMasuCntMenu8.Checked = false;
			}
			else if(mSetting.mMasuCntMenu == ReversiConst.DEF_MASU_CNT_12)
			{
				radioButtonMasuCntMenu1.Checked = false;
				radioButtonMasuCntMenu2.Checked = false;
				radioButtonMasuCntMenu3.Checked = false;
				radioButtonMasuCntMenu4.Checked = true;
				radioButtonMasuCntMenu5.Checked = false;
				radioButtonMasuCntMenu6.Checked = false;
				radioButtonMasuCntMenu7.Checked = false;
				radioButtonMasuCntMenu8.Checked = false;
			}
			else if(mSetting.mMasuCntMenu == ReversiConst.DEF_MASU_CNT_14)
			{
				radioButtonMasuCntMenu1.Checked = false;
				radioButtonMasuCntMenu2.Checked = false;
				radioButtonMasuCntMenu3.Checked = false;
				radioButtonMasuCntMenu4.Checked = false;
				radioButtonMasuCntMenu5.Checked = true;
				radioButtonMasuCntMenu6.Checked = false;
				radioButtonMasuCntMenu7.Checked = false;
				radioButtonMasuCntMenu8.Checked = false;
			}
			else if(mSetting.mMasuCntMenu == ReversiConst.DEF_MASU_CNT_16)
			{
				radioButtonMasuCntMenu1.Checked = false;
				radioButtonMasuCntMenu2.Checked = false;
				radioButtonMasuCntMenu3.Checked = false;
				radioButtonMasuCntMenu4.Checked = false;
				radioButtonMasuCntMenu5.Checked = false;
				radioButtonMasuCntMenu6.Checked = true;
				radioButtonMasuCntMenu7.Checked = false;
				radioButtonMasuCntMenu8.Checked = false;
			}
			else if(mSetting.mMasuCntMenu == ReversiConst.DEF_MASU_CNT_18)
			{
				radioButtonMasuCntMenu1.Checked = false;
				radioButtonMasuCntMenu2.Checked = false;
				radioButtonMasuCntMenu3.Checked = false;
				radioButtonMasuCntMenu4.Checked = false;
				radioButtonMasuCntMenu5.Checked = false;
				radioButtonMasuCntMenu6.Checked = false;
				radioButtonMasuCntMenu7.Checked = true;
				radioButtonMasuCntMenu8.Checked = false;
			}
			else
			{
				radioButtonMasuCntMenu1.Checked = false;
				radioButtonMasuCntMenu2.Checked = false;
				radioButtonMasuCntMenu3.Checked = false;
				radioButtonMasuCntMenu4.Checked = false;
				radioButtonMasuCntMenu5.Checked = false;
				radioButtonMasuCntMenu6.Checked = false;
				radioButtonMasuCntMenu7.Checked = false;
				radioButtonMasuCntMenu8.Checked = true;
			}
			pictureBoxPlayerColor1.BackColor = mSetting.mPlayerColor1;
			pictureBoxPlayerColor2.BackColor = mSetting.mPlayerColor2;
			pictureBoxBackGroundColor.BackColor = mSetting.mBackGroundColor;
			pictureBoxBorderColor.BackColor = mSetting.mBorderColor;
			themeComboBox.SelectedIndex = mSetting.mTheme >= 0 && mSetting.mTheme < ReversiTheme.Count ? mSetting.mTheme : 0;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			フォームから設定を読み込み
		///	@fn				void reflectSettingForm()
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void loadSettingForm()
		{
			// *** 現在のモード *** //
			if(radioButtonMode1.Checked == true)			mSetting.mMode = ReversiConst.DEF_MODE_ONE;
			else											mSetting.mMode = ReversiConst.DEF_MODE_TWO;
			// *** 現在のタイプ *** //
			if(radioButtonType1.Checked == true)			mSetting.mType = ReversiConst.DEF_TYPE_EASY;
			else if(radioButtonType2.Checked == true)		mSetting.mType = ReversiConst.DEF_TYPE_NOR;
			else if(this._radioButtonTypeFair.Checked == true)	mSetting.mType = ReversiConst.DEF_TYPE_FAIR;
			else											mSetting.mType = ReversiConst.DEF_TYPE_HARD;
			// *** プレイヤーの色 *** //
			if(radioButtonPlayer1.Checked == true)			mSetting.mPlayer = ReversiConst.REVERSI_STS_BLACK;
			else											mSetting.mPlayer = ReversiConst.REVERSI_STS_WHITE;
			// *** アシスト *** //
			if(radioButtonAssist1.Checked == true)			mSetting.mAssist = ReversiConst.DEF_ASSIST_OFF;
			else											mSetting.mAssist = ReversiConst.DEF_ASSIST_ON;
			// *** ゲームスピード *** //
			if(radioButtonGameSpd1.Checked == true)			mSetting.mGameSpd = ReversiConst.DEF_GAME_SPD_FAST;
			else if(radioButtonGameSpd2.Checked == true)	mSetting.mGameSpd = ReversiConst.DEF_GAME_SPD_MID;
			else											mSetting.mGameSpd = ReversiConst.DEF_GAME_SPD_SLOW;
			// *** ゲーム終了アニメーション *** //
			if(radioButtonEndAnim1.Checked == true)			mSetting.mEndAnim = ReversiConst.DEF_END_ANIM_OFF;
			else											mSetting.mEndAnim = ReversiConst.DEF_END_ANIM_ON;
			// *** マスの数 *** //
			if(radioButtonMasuCntMenu1.Checked == true)
			{
				mSetting.mMasuCntMenu	= ReversiConst.DEF_MASU_CNT_6;
				mSetting.mMasuCnt		= ReversiConst.DEF_MASU_CNT_6_VAL;
			}
			else if(radioButtonMasuCntMenu2.Checked == true)
			{
				mSetting.mMasuCntMenu	= ReversiConst.DEF_MASU_CNT_8;
				mSetting.mMasuCnt		= ReversiConst.DEF_MASU_CNT_8_VAL;
			}
			else if(radioButtonMasuCntMenu3.Checked == true)
			{
				mSetting.mMasuCntMenu	= ReversiConst.DEF_MASU_CNT_10;
				mSetting.mMasuCnt		= ReversiConst.DEF_MASU_CNT_10_VAL;
			}
			else if(radioButtonMasuCntMenu4.Checked == true)
			{
				mSetting.mMasuCntMenu	= ReversiConst.DEF_MASU_CNT_12;
				mSetting.mMasuCnt		= ReversiConst.DEF_MASU_CNT_12_VAL;
			}
			else if(radioButtonMasuCntMenu5.Checked == true)
			{
				mSetting.mMasuCntMenu	= ReversiConst.DEF_MASU_CNT_14;
				mSetting.mMasuCnt		= ReversiConst.DEF_MASU_CNT_14_VAL;
			}
			else if(radioButtonMasuCntMenu6.Checked == true)
			{
				mSetting.mMasuCntMenu	= ReversiConst.DEF_MASU_CNT_16;
				mSetting.mMasuCnt		= ReversiConst.DEF_MASU_CNT_16_VAL;
			}
			else if(radioButtonMasuCntMenu7.Checked == true)
			{
				mSetting.mMasuCntMenu	= ReversiConst.DEF_MASU_CNT_18;
				mSetting.mMasuCnt		= ReversiConst.DEF_MASU_CNT_18_VAL;
			}
			else
			{
				mSetting.mMasuCntMenu	= ReversiConst.DEF_MASU_CNT_20;
				mSetting.mMasuCnt		= ReversiConst.DEF_MASU_CNT_20_VAL;
			}
			mSetting.mPlayerColor1		= pictureBoxPlayerColor1.BackColor;
			mSetting.mPlayerColor2		= pictureBoxPlayerColor2.BackColor;
			mSetting.mBackGroundColor	= pictureBoxBackGroundColor.BackColor;
			mSetting.mBorderColor		= pictureBoxBorderColor.BackColor;
			mSetting.mTheme				= themeComboBox.SelectedIndex < 0 ? 0 : themeComboBox.SelectedIndex;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			プレイヤー1の色クリック
		///	@fn				void pictureBoxPlayerColor1_Click(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void pictureBoxPlayerColor1_Click(object sender, EventArgs e)
		{
			// ColorDialogクラスのインスタンスを作成
			ColorDialog cd = new ColorDialog();
			// はじめに選択されている色を設定
			cd.Color = pictureBoxPlayerColor1.BackColor;
			// ダイアログを表示する
			if (cd.ShowDialog() == DialogResult.OK)
			{
				// 選択された色の取得
				pictureBoxPlayerColor1.BackColor = cd.Color;
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			プレイヤー2の色クリック
		///	@fn				void buttonCancel_Click(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void pictureBoxPlayerColor2_Click(object sender, EventArgs e)
		{
			// ColorDialogクラスのインスタンスを作成
			ColorDialog cd = new ColorDialog();
			// はじめに選択されている色を設定
			cd.Color = pictureBoxPlayerColor2.BackColor;
			// ダイアログを表示する
			if (cd.ShowDialog() == DialogResult.OK)
			{
				// 選択された色の取得
				pictureBoxPlayerColor2.BackColor = cd.Color;
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			背景の色クリック
		///	@fn				void buttonCancel_Click(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void pictureBoxBackGroundColor_Click(object sender, EventArgs e)
		{
			// ColorDialogクラスのインスタンスを作成
			ColorDialog cd = new ColorDialog();
			// はじめに選択されている色を設定
			cd.Color = pictureBoxBackGroundColor.BackColor;
			// ダイアログを表示する
			if (cd.ShowDialog() == DialogResult.OK)
			{
				// 選択された色の取得
				pictureBoxBackGroundColor.BackColor = cd.Color;
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			枠線の色クリック
		///	@fn				void buttonCancel_Click(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void pictureBoxBorderColor_Click(object sender, EventArgs e)
		{
			// ColorDialogクラスのインスタンスを作成
			ColorDialog cd = new ColorDialog();
			// はじめに選択されている色を設定
			cd.Color = pictureBoxBorderColor.BackColor;
			// ダイアログを表示する
			if (cd.ShowDialog() == DialogResult.OK)
			{
				// 選択された色の取得
				pictureBoxBorderColor.BackColor = cd.Color;
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			デフォルト設定に戻すボタンクリック
		///	@fn				void buttonCancel_Click(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void buttonDefault_Click(object sender, EventArgs e)
		{
			mSetting.reset();
			this.checkBoxUpdateAuto.Checked = true;
			this.reflectSettingForm();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			保存ボタンクリック
		///	@fn				void buttonSave_Click(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void buttonSave_Click(object sender, EventArgs e)
		{
			this.loadSettingForm();
			if (this.updater != null) this.updater.setAuto(this.checkBoxUpdateAuto.Checked);
			this.DialogResult = DialogResult.OK;
			this.Close();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			キャンセルボタンクリック
		///	@fn				void buttonCancel_Click(object sender, EventArgs e)
		///	@param[in]		object sender
		///	@param[in]		EventArgs e
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void buttonCancel_Click(object sender, EventArgs e)
		{
			this.Close();
		}
	}
}
