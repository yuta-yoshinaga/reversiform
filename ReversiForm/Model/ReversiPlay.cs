////////////////////////////////////////////////////////////////////////////////
///	@file			ReversiPlay.cs
///	@brief			リバーシプレイクラス実装ファイル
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
using System.Linq;
using System.Text;
using System.Threading;

namespace ReversiForm
{
	////////////////////////////////////////////////////////////////////////////////
	///	@class		ReversiPlay
	///	@brief		リバーシプレイクラス
	///
	////////////////////////////////////////////////////////////////////////////////
	public class ReversiPlay
	{
		#region デリゲート
		public delegate void ViewMsgDlg(string title , string msg);
		public delegate void DrawSingle(int y, int x, int sts, int bk, string text);
		public delegate void CurColMsg(string text);
		public delegate void CurStsMsg(string text);
		public delegate void LastMove(int y, int x);
		public delegate void Moves(string text, bool canUndo);
		/// @brief 対局結果通知です。
		/// @fn void GameResult(int winner, int player, int level)
		public delegate void GameResult(int winner, int player, int level);
		#endregion

		#region メンバ変数
		private MyReversi _mReversi;							//!< リバーシクラス
		private ReversiSetting _mSetting;						//!< リバーシ設定クラス
		private int _mCurColor = 0;								//!< 現在の色
		private ReversiPoint[] _mCpu;							//!< CPU用ワーク
		private ReversiPoint[] _mEdge;							//!< CPU用角マスワーク
		private int _mPassEnaB = 0;								//!< 黒のパス有効フラグ
		private int _mPassEnaW = 0;								//!< 白のパス有効フラグ
		private int _mGameEndSts = 0;							//!< ゲーム終了ステータス
		private int _mPlayLock = 0;								//!< プレイロック
		private ViewMsgDlg _viewMsgDlg = null;					//!< メッセージコールバック
		private DrawSingle _drawSingle = null;					//!< 描画コールバック
		private CurColMsg _curColMsg = null;					//!< 現在の色メッセージコールバック
		private CurStsMsg _curStsMsg = null;					//!< 現在のステータスメッセージコールバック
		private System.Random r = new System.Random();			//!< 乱数
		private readonly object _playLock = new object();		//!< プレイ、待った、リセット排他制御
		private int _mUndone = 0;								//!< 待った使用フラグ
		private volatile int _mResetPending = 0;				//!< リセット待ち数
		private LastMove _lastMove = null;						//!< 最後の着手通知コールバック
		private Moves _moves = null;							//!< 手順通知コールバック
		private GameResult _gameResult = null;					//!< 対局結果通知コールバック
		#endregion

		#region プロパティ
		public MyReversi mReversi
		{
			get { return _mReversi; }
			set { _mReversi = value; }
		}
		public ReversiSetting mSetting
		{
			get { return _mSetting; }
			set { _mSetting = value; }
		}
		public int mCurColor
		{
			get { return _mCurColor; }
			set { _mCurColor = value; }
		}
		public ReversiPoint[] mCpu
		{
			get { return _mCpu; }
			set { _mCpu = value; }
		}
		public ReversiPoint[] mEdge
		{
			get { return _mEdge; }
			set { _mEdge = value; }
		}
		public int mPassEnaB
		{
			get { return _mPassEnaB; }
			set { _mPassEnaB = value; }
		}
		public int mPassEnaW
		{
			get { return _mPassEnaW; }
			set { _mPassEnaW = value; }
		}
		public int mGameEndSts
		{
			get { return _mGameEndSts; }
			set { _mGameEndSts = value; }
		}
		public int mPlayLock
		{
			get { return _mPlayLock; }
			set { _mPlayLock = value; }
		}
		public int mResetPending { get { return _mResetPending; } }
		public int mUndone { get { return _mUndone; } set { _mUndone = value; } }
		public LastMove lastMove { get { return _lastMove; } set { _lastMove = value; } }
		public Moves moves { get { return _moves; } set { _moves = value; } }
		/// @brief 対局結果通知コールバックです。
		/// @fn GameResult gameResult
		public GameResult gameResult { get { return _gameResult; } set { _gameResult = value; } }
		public ViewMsgDlg viewMsgDlg
		{
			get { return _viewMsgDlg; }
			set { _viewMsgDlg = value; }
		}
		public DrawSingle drawSingle
		{
			get { return _drawSingle; }
			set { _drawSingle = value; }
		}
		public CurColMsg curColMsg
		{
			get { return _curColMsg; }
			set { _curColMsg = value; }
		}
		public CurStsMsg curStsMsg
		{
			get { return _curStsMsg; }
			set { _curStsMsg = value; }
		}
		#endregion

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			コンストラクタ
		///	@fn				ReversiPlay()
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public ReversiPlay()
		{
			this.mReversi	= new MyReversi(ReversiConst.DEF_MASU_CNT_MAX_VAL, ReversiConst.DEF_MASU_CNT_MAX_VAL);
			this.mSetting	= new ReversiSetting();
			this.mCpu		= new ReversiPoint[ReversiConst.DEF_MASU_CNT_MAX_VAL * ReversiConst.DEF_MASU_CNT_MAX_VAL];
			this.mEdge		= new ReversiPoint[ReversiConst.DEF_MASU_CNT_MAX_VAL * ReversiConst.DEF_MASU_CNT_MAX_VAL];
			for (var i = 0; i < (ReversiConst.DEF_MASU_CNT_MAX_VAL * ReversiConst.DEF_MASU_CNT_MAX_VAL); i++) {
				this.mCpu[i]	= new ReversiPoint();
				this.mEdge[i]	= new ReversiPoint();
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			コピー
		///	@fn				ReversiPlay Clone()
		///	@return			オブジェクトコピー
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public ReversiPlay Clone()
		{
			return (ReversiPlay)MemberwiseClone();
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リバーシプレイ
		///	@fn				void reversiPlay(int y, int x)
		///	@param[in]		int y			Y座標
		///	@param[in]		int x			X座標
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void reversiPlay(int y, int x)
		{
			// *** 打っている間のクリックは、待たせずに捨てる *** //
			if (this.mPlayLock == 1 || !Monitor.TryEnter(this._playLock, 0)) return;
			try
			{
				this.mPlayLock = 1;
				this.reversiPlayMain(y, x);
				if (this.mResetPending == 0) this.sendMoves();
			}
			finally
			{
				this.mPlayLock = 0;
				Monitor.Exit(this._playLock);
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リバーシプレイ本体
		///	@fn				void reversiPlayMain(int y, int x)
		///	@param[in]		int y			Y座標
		///	@param[in]		int x			X座標
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void reversiPlayMain(int y, int x)
		{
			int update = 0;
			int cpuEna = 0;
			int tmpCol = this.mCurColor;
			int pass = 0;

			if (this.mReversi.getColorEna(this.mCurColor) == 0) {
				if (this.mReversi.setMasuSts(this.mCurColor, y, x) == 0) {
					if (this.mSetting.mType == ReversiConst.DEF_TYPE_HARD) this.mReversi.AnalysisReversi(this.mPassEnaB, this.mPassEnaW);
					if (this.mSetting.mAssist == ReversiConst.DEF_ASSIST_ON) {
						// *** メッセージ送信 *** //
						this.execMessage(ReversiConst.LC_MSG_ERASE_INFO_ALL, null);
					}
					this.sendDrawMsg(y, x);												// 描画
					this.sendLastMove();
					// *** CPUの手番中に閉じても、この手が残るように知らせる *** //
					if (this.mSetting.mMode == ReversiConst.DEF_MODE_ONE) this.sendMoves();
					this.drawUpdate(ReversiConst.DEF_ASSIST_OFF);						// その他コマ描画
					if (this.mReversi.getGameEndSts() == 0) {
						if (tmpCol == ReversiConst.REVERSI_STS_BLACK) tmpCol = ReversiConst.REVERSI_STS_WHITE;
						else tmpCol = ReversiConst.REVERSI_STS_BLACK;
						if (this.mReversi.getColorEna(tmpCol) == 0) {
							if (this.mSetting.mMode == ReversiConst.DEF_MODE_ONE) {		// CPU対戦
								cpuEna = 1;
							} else {													// 二人対戦
								this.mCurColor = tmpCol;
								this.drawUpdate(this.mSetting.mAssist);					// 次のプレイヤーコマ描画
							}
						} else {
							// *** パスメッセージ *** //
							this.reversiPlayPass(tmpCol);
							pass = 1;
						}
					} else {
						// *** ゲーム終了メッセージ *** //
						this.reversiPlayEnd();
					}
					update = 1;
				} else {
					// *** エラーメッセージ *** //
					this.ViewMsgDlgLocal("エラー", "そのマスには置けません。");
				}
			} else {
				if (this.mReversi.getGameEndSts() == 0) {
					if (tmpCol == ReversiConst.REVERSI_STS_BLACK) tmpCol = ReversiConst.REVERSI_STS_WHITE;
					else tmpCol = ReversiConst.REVERSI_STS_BLACK;
					if (this.mReversi.getColorEna(tmpCol) == 0) {
						if (this.mSetting.mMode == ReversiConst.DEF_MODE_ONE) {			// CPU対戦
							update = 1;
							cpuEna = 1;
						} else {														// 二人対戦
							this.mCurColor = tmpCol;
						}
					} else {
						// *** パスメッセージ *** //
						this.reversiPlayPass(tmpCol);
						pass = 1;
					}
				} else {
					// *** ゲーム終了メッセージ *** //
					this.reversiPlayEnd();
				}
			}
			if (pass == 1) {
				if (this.mSetting.mMode == ReversiConst.DEF_MODE_ONE) {					// CPU対戦
					if (this.mSetting.mAssist == ReversiConst.DEF_ASSIST_ON) {
						// *** メッセージ送信 *** //
						this.execMessage(ReversiConst.LC_MSG_DRAW_INFO_ALL, null);
					}
				}
			}
			if (update == 1) {
				var waitTime = 0;
				if (cpuEna == 1) {
					waitTime = this.mSetting.mPlayCpuInterVal;
				}
				System.Threading.Thread.Sleep(waitTime);
				this.reversiPlaySub(cpuEna, tmpCol);
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リバーシプレイサブ
		///	@fn				void reversiPlaySub(int cpuEna, int tmpCol)
		///	@param[in]		int cpuEna
		///	@param[in]		int tmpCol
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void reversiPlaySub(int cpuEna, int tmpCol)
		{
			int ret;
			for (; ;) {
				if (this.mResetPending != 0) break;
				ret = this.reversiPlayCpu(tmpCol, cpuEna);
				cpuEna = 0;
				if (ret == 1) {
					if (this.mReversi.getGameEndSts() == 0) {
						if (this.mReversi.getColorEna(this.mCurColor) != 0) {
							// *** パスメッセージ *** //
							this.reversiPlayPass(this.mCurColor);
							cpuEna = 1;
						}
					} else {
						// *** ゲーム終了メッセージ *** //
						this.reversiPlayEnd();
					}
				}
				if (cpuEna == 0) break;
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リバーシプレイ終了
		///	@fn				void reversiPlayEnd()
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void reversiPlayEnd()
		{
			if (this.mGameEndSts == 0) {
				this.mGameEndSts = 1;
				// *** ゲーム終了メッセージ *** //
				string tmpMsg1, tmpMsg2, msgStr;
				int blk, whi;
				blk = this.mReversi.getBetCnt(ReversiConst.REVERSI_STS_BLACK);
				whi = this.mReversi.getBetCnt(ReversiConst.REVERSI_STS_WHITE);
				tmpMsg1 = "プレイヤー1 = " + blk.ToString() + " プレイヤー2 = " + whi.ToString();
				if (this.mSetting.mMode == ReversiConst.DEF_MODE_ONE) {
					if (whi == blk) tmpMsg2 = "引き分けです。";
					else if (whi < blk) {
						if (this.mCurColor == ReversiConst.REVERSI_STS_BLACK) tmpMsg2 = "あなたの勝ちです。";
						else tmpMsg2 = "あなたの負けです。";
					} else {
						if (this.mCurColor == ReversiConst.REVERSI_STS_WHITE) tmpMsg2 = "あなたの勝ちです。";
						else tmpMsg2 = "あなたの負けです。";
					}
				} else {
					if (whi == blk) tmpMsg2 = "引き分けです。";
					else if (whi < blk) tmpMsg2 = "プレイヤー1の勝ちです。";
					else tmpMsg2 = "プレイヤー2の勝ちです。";
				}
				msgStr = tmpMsg1 + tmpMsg2;
				if (this.mSetting.mMode == ReversiConst.DEF_MODE_ONE && this.mUndone != 0) msgStr += "\n待ったを使ったので、戦績には数えません。";
				int winner = ReversiConst.REVERSI_STS_NONE;
				if (whi < blk) winner = ReversiConst.REVERSI_STS_BLACK;
				else if (blk < whi) winner = ReversiConst.REVERSI_STS_WHITE;
				int player = this.mSetting.mMode == ReversiConst.DEF_MODE_ONE && this.mUndone == 0 ? this.mSetting.mPlayer : 0;
				// *** 終了アニメの途中でやめても戦績に残るように、先に知らせる *** //
				if (this._gameResult != null) this._gameResult(winner, player, this.mSetting.mType);
				if (this.mResetPending != 0) return;
				this.sendLastMove();									// 終了アニメに印を出さない
				var waitTime = this.gameEndAnimExec();					// 終了アニメ実行
				if (this.mResetPending != 0) return;
				this.mPlayLock = 1;
				System.Threading.Thread.Sleep(waitTime);
				this.sendLastMove();
				this.ViewMsgDlgLocal("ゲーム終了", msgStr);

				if (this.mSetting.mEndAnim == ReversiConst.DEF_END_ANIM_ON) {
					// *** メッセージ送信 *** //
					this.execMessage(ReversiConst.LC_MSG_CUR_COL, null);
					// *** メッセージ送信 *** //
					this.execMessage(ReversiConst.LC_MSG_CUR_STS, null);
				}
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リバーシプレイパス
		///	@fn				void reversiPlayPass(int color)
		///	@param[in]		int color		パス色
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void reversiPlayPass(int color)
		{
			if (this.mResetPending != 0) return;
			// *** パスメッセージ *** //
			if (this.mSetting.mMode == ReversiConst.DEF_MODE_ONE) {
				if (color == this.mCurColor) this.ViewMsgDlgLocal("", "あなたはパスです。");
				else this.ViewMsgDlgLocal("", "CPUはパスです。");
			} else {
				if (color == ReversiConst.REVERSI_STS_BLACK) this.ViewMsgDlgLocal("", "プレイヤー1はパスです。");
				else this.ViewMsgDlgLocal("", "プレイヤー2はパスです。");
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リバーシプレイコンピューター
		///	@fn				int reversiPlayCpu(int color, int cpuEna)
		///	@param[in]		int color		CPU色
		///	@param[in]		int cpuEna		CPU有効フラグ
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public int reversiPlayCpu(int color, int cpuEna)
		{
			int update = 0;
			int setY;
			int setX;

			for (; ;) {
				if (cpuEna == 1) {
					cpuEna = 0;
					// *** CPU対戦 *** //
					int pCnt = this.mReversi.getPointCnt(color);
					ReversiPoint pInfo = this.mReversi.getPoint(color, r.Next(pCnt));
					if (pInfo != null && this.mResetPending == 0) {
						setY = pInfo.y;
						setX = pInfo.x;
						if (this.mSetting.mType != ReversiConst.DEF_TYPE_EASY) {	// 強いコンピューター
							int cpuflg0, cpuflg1, cpuflg2, cpuflg3, mem, mem2, mem3, mem4, rcnt1, rcnt2, kadocnt, loop, pcnt, passCnt, othColor, othBet, ownBet, endZone;
							cpuflg0 = 0;
							cpuflg1 = 0;
							cpuflg2 = 0;
							cpuflg3 = 0;
							mem = -1;
							mem2 = -1;
							mem3 = -1;
							mem4 = -1;
							rcnt1 = 0;
							rcnt2 = 0;
							kadocnt = 0;
							loop = this.mSetting.mMasuCnt * this.mSetting.mMasuCnt;
							pcnt = 0;
							passCnt = 0;
							if (color == ReversiConst.REVERSI_STS_BLACK) othColor = ReversiConst.REVERSI_STS_WHITE;
							else othColor = ReversiConst.REVERSI_STS_BLACK;
							othBet = this.mReversi.getBetCnt(othColor);				// 対戦相手のコマ数
							ownBet = this.mReversi.getBetCnt(color);				// 自分のコマ数
							endZone = 0;
							if ((loop - (othBet + ownBet)) <= 16) endZone = 1;		// ゲーム終盤フラグON
							for (var i = 0; i < loop; i++) {
								this.mCpu[i].x = 0;
								this.mCpu[i].y = 0;
								this.mEdge[i].x = 0;
								this.mEdge[i].y = 0;
							}

							for (var i = 0; i < this.mSetting.mMasuCnt; i++) {
								for (var j = 0; j < this.mSetting.mMasuCnt; j++) {
									if (this.mReversi.getMasuStsEna(color, i, j) != 0) {
										// *** 角の一つ手前なら別のとこに格納 *** //
										if (this.mReversi.getEdgeSideOne(i, j) == 0) {
											this.mEdge[kadocnt].x = j;
											this.mEdge[kadocnt].y = i;
											kadocnt++;
										} else {
											this.mCpu[rcnt1].x = j;
											this.mCpu[rcnt1].y = i;
											rcnt1++;
										}
										if (this.mSetting.mType == ReversiConst.DEF_TYPE_NOR) {
											// *** 角に置けるなら優先的にとらせるため場所を記憶させる *** //
											if (this.mReversi.getEdgeSideZero(i, j) == 0) {
												cpuflg1 = 1;
												rcnt2 = (rcnt1 - 1);
											}
											// *** 角の二つ手前も優先的にとらせるため場所を記憶させる *** //
											if (cpuflg1 == 0) {
												if (this.mReversi.getEdgeSideTwo(i, j) == 0) {
													cpuflg2 = 1;
													rcnt2 = (rcnt1 - 1);
												}
											}
											// *** 角の三つ手前も優先的にとらせるため場所を記憶させる *** //
											if (cpuflg1 == 0 && cpuflg2 == 0) {
												if (this.mReversi.getEdgeSideThree(i, j) == 0) {
													cpuflg0 = 1;
													rcnt2 = (rcnt1 - 1);
												}
											}
										}
										// *** パーフェクトゲームなら *** //
										if (this.mReversi.getMasuStsCnt(color, i, j) == othBet) {
											setY = i;
											setX = j;
											pcnt = 1;
										}
										// *** 相手をパスさせるなら *** //
										if (pcnt == 0) {
											if (this.mReversi.getPassEna(color, i, j) != 0) {
												setY = i;
												setX = j;
												passCnt = 1;
											}
										}
									}
								}
							}

							if (pcnt == 0 && passCnt == 0) {
								var badPoint = -1;
								var goodPoint = -1;
								var pointCnt = -1;
								var ownPointCnt = -1;
								ReversiAnz tmpAnz;
								if (rcnt1 != 0) {
									for (var i = 0; i < rcnt1; i++) {
										if (this.mSetting.mType == ReversiConst.DEF_TYPE_HARD) {
											tmpAnz = this.mReversi.getPointAnz(color, this.mCpu[i].y, this.mCpu[i].x);
											if (tmpAnz != null) {
												if (badPoint == -1) {
													badPoint = tmpAnz.badPoint;
													goodPoint = tmpAnz.goodPoint;
													pointCnt = tmpAnz.pointCnt;
													ownPointCnt = tmpAnz.ownPointCnt;
													mem2 = i;
													mem3 = i;
													mem4 = i;
												} else {
													if (tmpAnz.badPoint < badPoint) {
														badPoint = tmpAnz.badPoint;
														mem2 = i;
													}
													if (goodPoint < tmpAnz.goodPoint) {
														goodPoint = tmpAnz.goodPoint;
														mem3 = i;
													}
													if (tmpAnz.pointCnt < pointCnt) {
														pointCnt = tmpAnz.pointCnt;
														ownPointCnt = tmpAnz.ownPointCnt;
														mem4 = i;
													} else if (tmpAnz.pointCnt == pointCnt) {
														if (ownPointCnt < tmpAnz.ownPointCnt) {
															ownPointCnt = tmpAnz.ownPointCnt;
															mem4 = i;
														}
													}
												}
											}
										}
										if (this.mReversi.getMasuStsEna(color, this.mCpu[i].y, this.mCpu[i].x) == 2) {
											mem = i;
										}
									}
									if (mem2 != -1) {
										if (endZone != 0) {							// 終盤なら枚数重視
											if (mem3 != -1) {
												mem2 = mem3;
											}
										} else {
											if (mem4 != -1) {
												mem2 = mem4;
											}
										}
										mem = mem2;
									}
									if (mem == -1) mem = r.Next(rcnt1);
								} else if (kadocnt != 0) {
									for (var i = 0; i < kadocnt; i++) {
										if (this.mSetting.mType == ReversiConst.DEF_TYPE_HARD) {
											tmpAnz = this.mReversi.getPointAnz(color, this.mEdge[i].y, this.mEdge[i].x);
											if (tmpAnz != null) {
												if (badPoint == -1) {
													badPoint = tmpAnz.badPoint;
													goodPoint = tmpAnz.goodPoint;
													pointCnt = tmpAnz.pointCnt;
													ownPointCnt = tmpAnz.ownPointCnt;
													mem2 = i;
													mem3 = i;
													mem4 = i;
												} else {
													if (tmpAnz.badPoint < badPoint) {
														badPoint = tmpAnz.badPoint;
														mem2 = i;
													}
													if (goodPoint < tmpAnz.goodPoint) {
														goodPoint = tmpAnz.goodPoint;
														mem3 = i;
													}
													if (tmpAnz.pointCnt < pointCnt) {
														pointCnt = tmpAnz.pointCnt;
														ownPointCnt = tmpAnz.ownPointCnt;
														mem4 = i;
													} else if (tmpAnz.pointCnt == pointCnt) {
														if (ownPointCnt < tmpAnz.ownPointCnt) {
															ownPointCnt = tmpAnz.ownPointCnt;
															mem4 = i;
														}
													}
												}
											}
										}
										if (this.mReversi.getMasuStsEna(color, this.mEdge[i].y, this.mEdge[i].x) == 2) {
											mem = i;
										}
									}
									if (mem2 != -1) {
										if (endZone != 0) {							// 終盤なら枚数重視
											if (mem3 != -1) {
												mem2 = mem3;
											}
										} else {
											if (mem4 != -1) {
												mem2 = mem4;
											}
										}
										mem = mem2;
									}
									if (mem == -1) mem = r.Next(kadocnt);
									// *** 置いても平気な角があればそこに置く*** //
									for (var i = 0; i < kadocnt; i++) {
										if (this.mReversi.checkEdge(color, this.mEdge[i].y, this.mEdge[i].x) != 0) {
											if ((cpuflg0 == 0) && (cpuflg1 == 0) && (cpuflg2 == 0)) {
												cpuflg3 = 1;
												rcnt2 = i;
											}
										}
									}
								}
								if ((cpuflg1 == 0) && (cpuflg2 == 0) && (cpuflg0 == 0) && (cpuflg3 == 0)) {
									rcnt2 = mem;
								}
								if (rcnt1 != 0) {
									setY = this.mCpu[rcnt2].y;
									setX = this.mCpu[rcnt2].x;
								} else if (kadocnt != 0) {
									setY = this.mEdge[rcnt2].y;
									setX = this.mEdge[rcnt2].x;
								}
							}
						}

						if (this.mResetPending == 0 && this.mReversi.setMasuSts(color, setY, setX) == 0) {
							if (this.mSetting.mType == ReversiConst.DEF_TYPE_HARD) this.mReversi.AnalysisReversi(this.mPassEnaB, this.mPassEnaW);
							this.sendDrawMsg(setY, setX);							// 描画
							this.sendLastMove();
							update = 1;
						}
					}
				} else {
					break;
				}
			}
			if (update == 1) {
				this.drawUpdate(ReversiConst.DEF_ASSIST_OFF);
				if (this.mSetting.mAssist == ReversiConst.DEF_ASSIST_ON) {
					// *** メッセージ送信 *** //
					this.execMessage(ReversiConst.LC_MSG_DRAW_INFO_ALL, null);
				}
			}

			return update;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			マス描画更新
		///	@fn				void drawUpdate(int assist)
		///	@param[in]		int assist	アシスト設定
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void drawUpdate(int assist)
		{
			if (assist == ReversiConst.DEF_ASSIST_ON) {
				for (var i = 0; i < this.mSetting.mMasuCnt; i++) {
					for (var j = 0; j < this.mSetting.mMasuCnt; j++) {
						this.sendDrawInfoMsg(i, j);
					}
				}
			}
			var waitTime = this.mSetting.mPlayDrawInterVal;
			for (var i = 0; i < this.mSetting.mMasuCnt; i++) {
				for (var j = 0; j < this.mSetting.mMasuCnt; j++) {
					if(this.mReversi.getMasuSts(i,j) != this.mReversi.getMasuStsOld(i,j)){
						System.Threading.Thread.Sleep(waitTime);
						this.sendDrawMsg(i, j);
					}
				}
			}
			// *** メッセージ送信 *** //
			this.execMessage(ReversiConst.LC_MSG_CUR_COL, null);
			// *** メッセージ送信 *** //
			this.execMessage(ReversiConst.LC_MSG_CUR_STS, null);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			マス描画強制更新
		///	@fn				void drawUpdateForcibly(int assist)
		///	@param[in]		int assist	アシスト設定
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void drawUpdateForcibly(int assist)
		{
			// *** メッセージ送信 *** //
			this.execMessage(ReversiConst.LC_MSG_DRAW_ALL, null);
			if (assist == ReversiConst.DEF_ASSIST_ON) {
				// *** メッセージ送信 *** //
				this.execMessage(ReversiConst.LC_MSG_DRAW_INFO_ALL, null);
			} else {
				// *** メッセージ送信 *** //
				this.execMessage(ReversiConst.LC_MSG_ERASE_INFO_ALL, null);
			}
			this.sendLastMove();
			// *** メッセージ送信 *** //
			this.execMessage(ReversiConst.LC_MSG_CUR_COL, null);
			// *** メッセージ送信 *** //
			this.execMessage(ReversiConst.LC_MSG_CUR_STS, null);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リセット処理
		///	@fn				void reset()
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void reset()
		{
			Interlocked.Increment(ref this._mResetPending);
			lock (this._playLock)
			{
				Interlocked.Decrement(ref this._mResetPending);
				this.resetMain();
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			リセット本体
		///	@fn				void resetMain()
		///	@return			ありません
		///
		////////////////////////////////////////////////////////////////////////////////
		private void resetMain()
		{
			this.mUndone = 0;
			this.mPassEnaB = 0;
			this.mPassEnaW = 0;
			this.setIntervals();

			this.mCurColor = this.mSetting.mPlayer;
			if (this.mSetting.mMode == ReversiConst.DEF_MODE_TWO) this.mCurColor = ReversiConst.REVERSI_STS_BLACK;

			this.mReversi.setMasuCnt(this.mSetting.mMasuCnt);											// マスの数設定

			this.mReversi.reset();
			if (this.mSetting.mMode == ReversiConst.DEF_MODE_ONE) {
				if (this.mCurColor == ReversiConst.REVERSI_STS_WHITE) {
					var pCnt = this.mReversi.getPointCnt(ReversiConst.REVERSI_STS_BLACK);
					ReversiPoint pInfo = this.mReversi.getPoint(ReversiConst.REVERSI_STS_BLACK, r.Next(pCnt));
					if (pInfo != null) {
						this.mReversi.setMasuSts(ReversiConst.REVERSI_STS_BLACK, pInfo.y, pInfo.x);
						if (this.mSetting.mType == ReversiConst.DEF_TYPE_HARD) this.mReversi.AnalysisReversi(this.mPassEnaB, this.mPassEnaW);
					}
				}
			}

			this.mPlayLock = 1;
			this.mGameEndSts = 0;

			this.drawUpdateForcibly(this.mSetting.mAssist);
			this.sendMoves();

			// *** 終了通知 *** //
			// *** メッセージ送信 *** //
			this.execMessage(ReversiConst.LC_MSG_DRAW_END, null);
		}

		/// @brief 指定された履歴を盤面に再生します。
		/// @fn void replayHistory(List<Tuple<int, int, int>> history)
		private void replayHistory(List<Tuple<int, int, int>> history)
		{
			this.mReversi.reset();
			this.mPassEnaB = this.mPassEnaW = 0;
			foreach (var move in history) {
				this.mReversi.setMasuSts(move.Item1, move.Item2, move.Item3);
				if (this.mSetting.mType == ReversiConst.DEF_TYPE_HARD) this.mReversi.AnalysisReversi(this.mPassEnaB, this.mPassEnaW);
			}
		}

		/// @brief ゲーム速度に応じた間隔を設定します。
		/// @fn void setIntervals()
		private void setIntervals()
		{
			if (this.mSetting.mGameSpd == ReversiConst.DEF_GAME_SPD_FAST) {
				this.mSetting.mPlayDrawInterVal = ReversiConst.DEF_GAME_SPD_FAST_VAL;					// 描画のインターバル(msec)
				this.mSetting.mPlayCpuInterVal = ReversiConst.DEF_GAME_SPD_FAST_VAL2;					// CPU対戦時のインターバル(msec)
			} else if (this.mSetting.mGameSpd == ReversiConst.DEF_GAME_SPD_MID) {
				this.mSetting.mPlayDrawInterVal = ReversiConst.DEF_GAME_SPD_MID_VAL;					// 描画のインターバル(msec)
				this.mSetting.mPlayCpuInterVal = ReversiConst.DEF_GAME_SPD_MID_VAL2;					// CPU対戦時のインターバル(msec)
			} else {
				this.mSetting.mPlayDrawInterVal = ReversiConst.DEF_GAME_SPD_SLOW_VAL;					// 描画のインターバル(msec)
				this.mSetting.mPlayCpuInterVal = ReversiConst.DEF_GAME_SPD_SLOW_VAL2;					// CPU対戦時のインターバル(msec)
			}
		}

		/// @brief 手順を文字列にします。例 1e3 2f5 (色、列、行)
		/// @fn string movesText()
		private string movesText()
		{
			var entries = new List<string>();
			for (int i = 0; i < this.mReversi.getHistoryCnt(); i++)
			{
				ReversiHistory item = this.mReversi.getHistory(i);
				entries.Add(item.color.ToString() + (char)('a' + item.point.x) + (item.point.y + 1).ToString());
			}
			return string.Join(" ", entries);
		}

		/// @brief 現在の対局を保存用データにします。
		/// @fn ReversiSave getSave()
		public ReversiSave getSave()
		{
			if (this.mGameEndSts != 0 || this.mReversi.getHistoryCnt() == 0) return null;
			return new ReversiSave {
				mMode = this.mSetting.mMode,
				mType = this.mSetting.mType,
				mPlayer = this.mSetting.mPlayer,
				mMasuCnt = this.mSetting.mMasuCnt,
				mUndone = this.mUndone,
				mMoves = this.movesText()
			};
		}

		/// @brief 保存データから合法な対局を復元します。
		/// @fn bool restore(ReversiSave save)
		public bool restore(ReversiSave save)
		{
			if (save == null || !this.sameRules(save.mMode, save.mType, save.mPlayer, save.mMasuCnt)) return false;
			if ((save.mUndone != 0 && save.mUndone != 1) || string.IsNullOrEmpty(save.mMoves)) return false;
			// *** 壊れた手順で今の盤を変えないように、別の盤で確かめる *** //
			var check = new MyReversi(ReversiConst.DEF_MASU_CNT_MAX_VAL, ReversiConst.DEF_MASU_CNT_MAX_VAL);
			if (check.setMasuCnt(this.mSetting.mMasuCnt) != 0) return false;
			check.reset();
			int color = ReversiConst.REVERSI_STS_BLACK;
			foreach (string entry in save.mMoves.Split(' ')) {
				int row;
				if (!System.Text.RegularExpressions.Regex.IsMatch(entry, @"\A[12][a-z][1-9][0-9]?\z")) return false;
				row = int.Parse(entry.Substring(2));
				if (row > this.mSetting.mMasuCnt || entry[1] - 'a' >= this.mSetting.mMasuCnt) return false;
				if (check.getGameEndSts() != 0) return false;
				while (check.getColorEna(color) != 0) color = this.otherColor(color);						// 置けない色は飛ばす
				if (entry[0] - '0' != color || check.setMasuSts(color, row - 1, entry[1] - 'a') != 0) return false;
				if (this.mSetting.mType == ReversiConst.DEF_TYPE_HARD) check.AnalysisReversi(0, 0);
				color = this.otherColor(color);
			}
			if (check.getGameEndSts() != 0) return false;
			while (check.getColorEna(color) != 0) color = this.otherColor(color);
			// *** CPUの手番で閉じた対局は、CPUが打つところから続ける *** //
			bool cpuTurn = this.mSetting.mMode == ReversiConst.DEF_MODE_ONE && color != this.mSetting.mPlayer;
			Interlocked.Increment(ref this._mResetPending);
			lock (this._playLock) {
				Interlocked.Decrement(ref this._mResetPending);
				this.setIntervals();
				this.mReversi = check;
				this.mCurColor = cpuTurn ? this.mSetting.mPlayer : color;
				this.mUndone = save.mUndone;
				this.mPassEnaB = this.mPassEnaW = 0;
				this.mGameEndSts = 0;
				this.mPlayLock = 1;
				try {
					this.drawUpdateForcibly(cpuTurn ? ReversiConst.DEF_ASSIST_OFF : this.mSetting.mAssist);
					if (cpuTurn) this.reversiPlaySub(1, color);
					if (this.mResetPending == 0) this.sendMoves();
				} finally {
					this.mPlayLock = 0;
				}
			}
			return true;
		}

		/// @brief 相手の色を取得します。
		/// @fn int otherColor(int color)
		private int otherColor(int color)
		{
			return color == ReversiConst.REVERSI_STS_BLACK ? ReversiConst.REVERSI_STS_WHITE : ReversiConst.REVERSI_STS_BLACK;
		}

		/// @brief 現在の対局を設定変更後も続けられるか確認します。
		/// @fn bool canContinue(ReversiSetting setting)
		public bool canContinue(ReversiSetting setting)
		{
			return this.mGameEndSts == 0 && this.sameRules(setting.mMode, setting.mType, setting.mPlayer, setting.mMasuCnt);
		}

		/// @brief 今の対局と同じ条件か確認します。
		/// @fn bool sameRules(int mode, int type, int player, int size)
		private bool sameRules(int mode, int type, int player, int size)
		{
			return mode == this.mSetting.mMode && type == this.mSetting.mType && player == this.mSetting.mPlayer && size == this.mSetting.mMasuCnt;
		}

		/// @brief 対局設定を変更して盤面を再描画します。
		/// @fn void changeSetting(ReversiSetting setting)
		public void changeSetting(ReversiSetting setting)
		{
			lock (this._playLock) {
				this.mSetting = setting;
				this.setIntervals();
				this.drawUpdateForcibly(this.mSetting.mAssist);
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			待ったのあとに残す手数を取得
		///	@fn				int movesToKeep()
		///	@return			残す手数 -1 : 待ったできない
		///
		////////////////////////////////////////////////////////////////////////////////
		public int movesToKeep()
		{
			if (this.mGameEndSts != 0) return -1;
			int count = this.mReversi.getHistoryCnt();
			if (count == 0) return -1;
			if (this.mSetting.mMode == ReversiConst.DEF_MODE_TWO) return count - 1;
			for (int i = count - 1; i >= 0; i--) if (this.mReversi.getHistory(i).color == this.mSetting.mPlayer) return i;
			return -1;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			待った
		///	@fn				void undo()
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		public void undo()
		{
			if (this.mPlayLock == 1 || !Monitor.TryEnter(this._playLock, 0)) return;
			try
			{
				int keep = this.movesToKeep();
				if (keep < 0) return;
				var history = new List<Tuple<int, int, int>>();
				for (int i = 0; i < keep; i++)
				{
					ReversiHistory item = this.mReversi.getHistory(i);
					history.Add(Tuple.Create(item.color, item.point.y, item.point.x));
				}
				int takenBackColor = this.mReversi.getHistory(keep).color;
				this.replayHistory(history);
				this.mCurColor = this.mSetting.mMode == ReversiConst.DEF_MODE_ONE ? this.mSetting.mPlayer : takenBackColor;
				this.mUndone = 1;
				this.drawUpdateForcibly(this.mSetting.mAssist);
				this.sendMoves();
			}
			finally
			{
				this.mPlayLock = 0;
				Monitor.Exit(this._playLock);
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			手順を通知
		///	@fn				void sendMoves()
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		public void sendMoves()
		{
			if (this._moves == null) return;
			this._moves(this.movesText(), this.movesToKeep() >= 0);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			最後の着手を通知
		///	@fn				void sendLastMove()
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		public void sendLastMove()
		{
			if (this._lastMove == null) return;
			int count = this.mReversi.getHistoryCnt();
			if (count == 0 || (this.mGameEndSts != 0 && this.mSetting.mEndAnim == ReversiConst.DEF_END_ANIM_ON)) this._lastMove(-1, -1);
			else
			{
				ReversiPoint point = this.mReversi.getHistory(count - 1).point;
				this._lastMove(point.y, point.x);
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			ゲーム終了アニメーション
		///	@fn				int gameEndAnimExec()
		///	@return			ウェイト時間
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public int gameEndAnimExec()
		{
			int bCnt, wCnt;
			int ret = 0;

			if (this.mSetting.mEndAnim == ReversiConst.DEF_END_ANIM_ON) {
				bCnt = this.mReversi.getBetCnt(ReversiConst.REVERSI_STS_BLACK);
				wCnt = this.mReversi.getBetCnt(ReversiConst.REVERSI_STS_WHITE);

				// *** 色、コマ数表示消去 *** //
				// *** メッセージ送信 *** //
				this.execMessage(ReversiConst.LC_MSG_CUR_COL_ERASE, null);
				// *** メッセージ送信 *** //
				this.execMessage(ReversiConst.LC_MSG_CUR_STS_ERASE, null);

				System.Threading.Thread.Sleep(this.mSetting.mEndInterVal);
				// *** マス消去 *** //
				for (var i = 0; i < this.mSetting.mMasuCnt; i++) {
					for (var j = 0; j < this.mSetting.mMasuCnt; j++) {
						this.mReversi.setMasuStsForcibly(ReversiConst.REVERSI_STS_NONE, i, j);
					}
				}
				// *** メッセージ送信 *** //
				this.execMessage(ReversiConst.LC_MSG_ERASE_ALL, null);

				// *** マス描画 *** //
				int bCnt2, wCnt2, bEnd, wEnd;
				bCnt2 = 0;
				wCnt2 = 0;
				bEnd = 0;
				wEnd = 0;
				for (var i = 0; i < this.mSetting.mMasuCnt; i++) {
					for (var j = 0; j < this.mSetting.mMasuCnt; j++) {
						if (this.mResetPending != 0) return ret;
						if (bCnt2 < bCnt) {
							bCnt2++;
							this.mReversi.setMasuStsForcibly(ReversiConst.REVERSI_STS_BLACK, i, j);
							this.sendDrawMsg(i, j);
						} else {
							bEnd = 1;
						}
						if (wCnt2 < wCnt) {
							wCnt2++;
							this.mReversi.setMasuStsForcibly(ReversiConst.REVERSI_STS_WHITE, (this.mSetting.mMasuCnt - 1) - i, (this.mSetting.mMasuCnt - 1) - j);
							this.sendDrawMsg((this.mSetting.mMasuCnt - 1) - i, (this.mSetting.mMasuCnt - 1) - j);
						} else {
							wEnd = 1;
						}
						if (bEnd == 1 && wEnd == 1) {
							break;
						}else{
							System.Threading.Thread.Sleep(this.mSetting.mEndDrawInterVal);
						}
					}
				}
				ret = 0;
			}
			return ret;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			描画メッセージ送信
		///	@fn				void sendDrawMsg(int y, int x)
		///	@param[in]		int y			Y座標
		///	@param[in]		int x			X座標
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void sendDrawMsg(int y, int x)
		{
			ReversiPoint mTmpPoint = new ReversiPoint();
			mTmpPoint.y = y;
			mTmpPoint.x = x;
			// *** メッセージ送信 *** //
			this.execMessage(ReversiConst.LC_MSG_DRAW, mTmpPoint);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			情報描画メッセージ送信
		///	@fn				void sendDrawInfoMsg(int y, int x)
		///	@param[in]		int y			Y座標
		///	@param[in]		int x			X座標
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		public void sendDrawInfoMsg(int y, int x)
		{
			ReversiPoint mTmpPoint = new ReversiPoint();
			mTmpPoint.y = y;
			mTmpPoint.x = x;
			// *** メッセージ送信 *** //
			this.execMessage(ReversiConst.LC_MSG_DRAW_INFO, mTmpPoint);
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			メッセージ
		///	@fn				void execMessage(int what, var obj)
		///	@param[in]		int what
		///	@param[in]		var obj
		///	@return			ありません
		///	@author			Yuta Yoshinaga
		///	@date			2017.10.20
		///
		////////////////////////////////////////////////////////////////////////////////
		private void execMessage(int what, Object obj)
		{
			int dMode, dBack, dCnt;
			if (what == ReversiConst.LC_MSG_DRAW) {
				// *** マス描画 *** //
				ReversiPoint msgPoint = (ReversiPoint)obj;
				dMode = this.mReversi.getMasuSts(msgPoint.y, msgPoint.x);
				dBack = this.mReversi.getMasuStsEna(this.mCurColor, msgPoint.y, msgPoint.x);
				dCnt = this.mReversi.getMasuStsCnt(this.mCurColor, msgPoint.y, msgPoint.x);
				this.DrawSingleLocal(msgPoint.y, msgPoint.x, dMode, dBack, dCnt.ToString());
			} else if (what == ReversiConst.LC_MSG_ERASE) {
				// *** マス消去 *** //
				ReversiPoint msgPoint = (ReversiPoint)obj;
				this.DrawSingleLocal(msgPoint.y, msgPoint.x, 0, 0, "0");
			} else if (what == ReversiConst.LC_MSG_DRAW_INFO) {
				// *** マス情報描画 *** //
				ReversiPoint msgPoint = (ReversiPoint)obj;
				dMode = this.mReversi.getMasuSts(msgPoint.y, msgPoint.x);
				dBack = this.mReversi.getMasuStsEna(this.mCurColor, msgPoint.y, msgPoint.x);
				dCnt = this.mReversi.getMasuStsCnt(this.mCurColor, msgPoint.y, msgPoint.x);
				this.DrawSingleLocal(msgPoint.y, msgPoint.x, dMode, dBack, dCnt.ToString());
			} else if (what == ReversiConst.LC_MSG_ERASE_INFO) {
				// *** マス情報消去 *** //
				ReversiPoint msgPoint = (ReversiPoint)obj;
				dMode = this.mReversi.getMasuSts(msgPoint.y, msgPoint.x);
				this.DrawSingleLocal(msgPoint.y, msgPoint.x, dMode, 0, "0");
			} else if (what == ReversiConst.LC_MSG_DRAW_ALL) {
				// *** 全マス描画 *** //
				for (var i = 0; i < this.mSetting.mMasuCnt; i++) {
					for (var j = 0; j < this.mSetting.mMasuCnt; j++) {
						dMode = this.mReversi.getMasuSts(i, j);
						dBack = this.mReversi.getMasuStsEna(this.mCurColor, i, j);
						dCnt = this.mReversi.getMasuStsCnt(this.mCurColor, i, j);
						this.DrawSingleLocal(i, j, dMode, dBack, dCnt.ToString());
					}
				}
			} else if (what == ReversiConst.LC_MSG_ERASE_ALL) {
				// *** 全マス消去 *** //
				for (var i = 0; i < this.mSetting.mMasuCnt; i++) {
					for (var j = 0; j < this.mSetting.mMasuCnt; j++) {
						this.DrawSingleLocal(i, j, 0, 0, "0");
					}
				}
			} else if (what == ReversiConst.LC_MSG_DRAW_INFO_ALL) {
				// *** 全マス情報描画 *** //
				for (var i = 0; i < this.mSetting.mMasuCnt; i++) {
					for (var j = 0; j < this.mSetting.mMasuCnt; j++) {
						dMode = this.mReversi.getMasuSts(i, j);
						dBack = this.mReversi.getMasuStsEna(this.mCurColor, i, j);
						dCnt = this.mReversi.getMasuStsCnt(this.mCurColor, i, j);
						this.DrawSingleLocal(i, j, dMode, dBack, dCnt.ToString());
					}
				}
			} else if (what == ReversiConst.LC_MSG_ERASE_INFO_ALL) {
				// *** 全マス情報消去 *** //
				for (var i = 0; i < this.mSetting.mMasuCnt; i++) {
					for (var j = 0; j < this.mSetting.mMasuCnt; j++) {
						dMode = this.mReversi.getMasuSts(i, j);
						this.DrawSingleLocal(i, j, dMode, 0, "0");
					}
				}
			} else if (what == ReversiConst.LC_MSG_DRAW_END) {
				this.mPlayLock = 0;
			} else if (what == ReversiConst.LC_MSG_CUR_COL) {
				string tmpStr = "";
				if (this.mSetting.mMode == ReversiConst.DEF_MODE_ONE) {
					if (this.mCurColor == ReversiConst.REVERSI_STS_BLACK) tmpStr = "あなたはプレイヤー1です ";
					else tmpStr = "あなたはプレイヤー2です ";
				} else {
					if (this.mCurColor == ReversiConst.REVERSI_STS_BLACK) tmpStr = "プレイヤー1の番です ";
					else tmpStr = "プレイヤー2の番です ";
				}
				this.CurColMsgLocal(tmpStr);
			} else if (what == ReversiConst.LC_MSG_CUR_COL_ERASE) {
				this.CurColMsgLocal("");
			} else if (what == ReversiConst.LC_MSG_CUR_STS) {
				string tmpStr = "プレイヤー1 = " + this.mReversi.getBetCnt(ReversiConst.REVERSI_STS_BLACK) + " プレイヤー2 = " + this.mReversi.getBetCnt(ReversiConst.REVERSI_STS_WHITE);
				this.CurStsMsgLocal(tmpStr);
			} else if (what == ReversiConst.LC_MSG_CUR_STS_ERASE) {
				this.CurStsMsgLocal("");
			} else if (what == ReversiConst.LC_MSG_MSG_DLG) {
			} else if (what == ReversiConst.LC_MSG_DRAW_ALL_RESET) {
			}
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
		private void ViewMsgDlgLocal(string title , string msg)
		{
			if(this.viewMsgDlg != null) this.viewMsgDlg(title, msg);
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
		private void DrawSingleLocal(int y, int x, int sts, int bk, string text)
		{
			if(this.drawSingle != null) this.drawSingle(y, x, sts, bk, text);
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
		private void CurColMsgLocal(string text)
		{
			if(this.curColMsg != null) this.curColMsg(text);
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
		private void CurStsMsgLocal(string text)
		{
			if(this.curStsMsg != null) this.curStsMsg(text);
		}
	}
}
