////////////////////////////////////////////////////////////////////////////////
///	@file			ReversiSearch.cs
///	@brief			先読みでCPUの手を選択するクラス実装ファイル
///
////////////////////////////////////////////////////////////////////////////////

using System;
using System.Linq;

namespace ReversiForm
{
	////////////////////////////////////////////////////////////////////////////////
	///	@class		ReversiSearch
	///	@brief		反復深化とアルファ・ベータ法で相手の応手を読むクラスです
	///
	////////////////////////////////////////////////////////////////////////////////
	public class ReversiSearch
	{
		private const int CornerValue = 100;					//!< 8マスの盤での角の価値
		private const int XSquarePenalty = 50;					//!< 空いた角の斜め隣にあるコマの減点
		private const int CSquarePenalty = 25;					//!< 空いた角の縦横の隣にあるコマの減点
		private const int MobilityValue = 10;					//!< 置けるマス1つの価値
		private const int FrontierPenalty = 2;					//!< 空きマスに接しているコマの減点
		private const int TerminalValue = 10000;				//!< 終局でのコマ1つの差の価値
		private const int StopCheckInterval = 256;				//!< 中断を確認する局面数の間隔
		private readonly int _size;								//!< 盤の大きさ
		private readonly int _width;							//!< 番兵を含む盤の幅
		private readonly int[] _steps;							//!< 八方向の隣までの差
		private readonly int[] _corners;						//!< 角の位置
		private readonly int[] _inward;							//!< 角ごとの、縦と横に盤の内側へ進む差 (2つずつ)
		private readonly int[] _board;							//!< 番兵を含む盤面
		private readonly int[] _empties;						//!< 初めに空いていた位置
		private readonly int[][] _moveBuffers;					//!< 段ごとの手
		private readonly int[] _undo;							//!< ひっくり返した位置の履歴
		private readonly Random _random;						//!< 乱数
		private readonly Func<bool> _shouldStop;				//!< 中断判定
		private int _tries;										//!< 調べたマスの数
		private int _budget;									//!< 調べるマスの上限
		private int _nodes;										//!< 調べた局面の数
		private bool _aborted;									//!< 読みを打ち切ったか

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			コンストラクタ
		///	@fn				ReversiSearch(int[] stones, int size, Random random, Func<bool> shouldStop = null)
		///	@param[in]		stones			盤面
		///	@param[in]		size			盤の大きさ
		///	@param[in]		random			乱数
		///	@param[in]		shouldStop		中断判定
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		public ReversiSearch(int[] stones, int size, Random random, Func<bool> shouldStop = null)
		{
			this._size = size;
			this._width = size + 2;
			this._steps = new[] { -this._width - 1, -this._width, -this._width + 1, -1, 1, this._width - 1, this._width, this._width + 1 };
			this._board = new int[this._width * this._width];
			for (var i = 0; i < this._board.Length; i++) this._board[i] = -1;
			this._empties = new int[stones.Count(stone => stone == ReversiConst.REVERSI_STS_NONE)];
			int emptyCount = 0;
			for (var square = 0; square < stones.Length; square++)
			{
				int at = this.ToIndex(square);
				this._board[at] = stones[square];
				if (stones[square] == ReversiConst.REVERSI_STS_NONE) this._empties[emptyCount++] = at;
			}
			int first = this._width + 1, last = size - 1;
			this._corners = new[] { first, first + last, first + last * this._width, first + last * this._width + last };
			this._inward = new[] { this._width, 1, this._width, -1, -this._width, 1, -this._width, -1 };
			// *** 一手ごとにパスが入っても足りる段数 *** //
			this._moveBuffers = new int[emptyCount * 2 + 2][];
			for (var ply = 0; ply < this._moveBuffers.Length; ply++) this._moveBuffers[ply] = new int[emptyCount];
			this._undo = new int[(emptyCount + 1) * stones.Length];
			this._random = random;
			this._shouldStop = shouldStop;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			強さに応じて探索予算を返します
		///	@fn				static int budget(int type, int size = 8)
		///	@param[in]		type			CPUの強さ
		///	@param[in]		size			盤の大きさ
		///	@return			探索で調べるマスの上限
		////////////////////////////////////////////////////////////////////////////////
		public static int budget(int type, int size = 8)
		{
			if (type == ReversiConst.DEF_TYPE_HARD) return 8000000;
			return 20000 * size * size * size / 512;									// 大きな盤でも返し手まで読めるようにする
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			反復深化で最善手を選びます
		///	@fn				int best(int[] moves, int color, int budget)
		///	@param[in]		moves			合法手
		///	@param[in]		color			手番
		///	@param[in]		budget			探索で調べるマスの上限
		///	@return			選んだマス
		////////////////////////////////////////////////////////////////////////////////
		public int best(int[] moves, int color, int budget)
		{
			if (moves.Length <= 1) return moves[0];
			int[] order = moves.OrderBy(move => this._random.Next()).ToArray();			// 同じ値の手は対局ごとに変わる
			int bestMove = order[0];
			this._tries = 0;
			this._nodes = 0;
			this._aborted = false;
			for (var depth = 1; depth <= this._empties.Length; depth++)
			{
				this._budget = depth == 1 ? int.MaxValue : budget;						// 深さ1は必ず読み終える
				int alpha = -int.MaxValue;
				int depthBest = order[0];
				for (var i = 0; i < order.Length; i++)
				{
					int at = this.ToIndex(order[i]);
					int top = this.Apply(at, color, 0);
					int value = -this.Search(depth - 1, 3 - color, -int.MaxValue, -alpha, 1, top);
					this.Undo(at, 3 - color, 0, top);
					if (this._aborted) return bestMove;
					if (value > alpha) { alpha = value; depthBest = order[i]; }
				}
				bestMove = depthBest;
				this.MoveToFront(order, order.Length, bestMove);
				if (this._tries >= budget) break;
			}
			return bestMove;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			指定した手を探索順の先頭へ移します
		///	@fn				void MoveToFront(int[] moves, int count, int move)
		///	@param[in]		moves			手の配列
		///	@param[in]		count			手の数
		///	@param[in]		move			先頭へ移す手
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		private void MoveToFront(int[] moves, int count, int move)
		{
			for (var i = 0; i < count; i++)
			{
				if (moves[i] != move) continue;
				for (var j = i; j > 0; j--) moves[j] = moves[j - 1];
				moves[0] = move;
				return;
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			negamax とアルファ・ベータ法で局面を探索します
		///	@fn				int Search(int depth, int color, int alpha, int beta, int ply, int stack)
		///	@param[in]		depth			残りの深さ
		///	@param[in]		color			手番
		///	@param[in]		alpha			下限値
		///	@param[in]		beta			上限値
		///	@param[in]		ply			現在の段
		///	@param[in]		stack			変更履歴の先頭
		///	@return			手番側から見た評価値
		////////////////////////////////////////////////////////////////////////////////
		private int Search(int depth, int color, int alpha, int beta, int ply, int stack)
		{
			this._nodes++;
			if (this._tries >= this._budget || (this._shouldStop != null && this._nodes % StopCheckInterval == 0 && this._shouldStop())) this._aborted = true;
			if (this._aborted) return 0;
			int[] moves = this._moveBuffers[ply];
			int count = this.GenerateMoves(color, moves);
			if (depth <= 0 || count == 0)
			{
				int otherCount = this.CountMoves(3 - color);
				if (count == 0 && otherCount == 0) return this.TerminalScore(color);
				if (depth <= 0) return this.Evaluate(color, count - otherCount);
				return -this.Search(depth, 3 - color, -beta, -alpha, ply + 1, stack);	// パス
			}
			this.OrderMoves(moves, count);
			int best = -int.MaxValue;
			for (var i = 0; i < count; i++)
			{
				int top = this.Apply(moves[i], color, stack);
				int value = -this.Search(depth - 1, 3 - color, -beta, -alpha, ply + 1, top);
				this.Undo(moves[i], 3 - color, stack, top);
				if (this._aborted) return 0;
				if (value > best) best = value;
				if (value > alpha) alpha = value;
				if (alpha >= beta) break;
			}
			return best;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			手番側の合法手を列挙します
		///	@fn				int GenerateMoves(int color, int[] moves)
		///	@param[in]		color			手番
		///	@param[out]		moves			合法手の出力先
		///	@return			合法手の数
		////////////////////////////////////////////////////////////////////////////////
		private int GenerateMoves(int color, int[] moves)
		{
			int count = 0;
			for (var i = 0; i < this._empties.Length; i++)
			{
				if (this.CanMove(this._empties[i], color)) moves[count++] = this._empties[i];
			}
			return count;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			合法手の数を数えます
		///	@fn				int CountMoves(int color)
		///	@param[in]		color			手番
		///	@return			合法手の数
		////////////////////////////////////////////////////////////////////////////////
		private int CountMoves(int color)
		{
			int count = 0;
			for (var i = 0; i < this._empties.Length; i++)
			{
				if (this.CanMove(this._empties[i], color)) count++;
			}
			return count;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			盤上の位置に合法手を打てるか調べます
		///	@fn				bool CanMove(int at, int color)
		///	@param[in]		at			盤上の位置
		///	@param[in]		color			手番
		///	@return			合法手なら true
		////////////////////////////////////////////////////////////////////////////////
		private bool CanMove(int at, int color)
		{
			if (this._board[at] != ReversiConst.REVERSI_STS_NONE) return false;
			this._tries++;
			for (var d = 0; d < this._steps.Length; d++)
			{
				int index = at + this._steps[d];
				if (this._board[index] != 3 - color) continue;
				while (this._board[index] == 3 - color) index += this._steps[d];
				if (this._board[index] == color) return true;
			}
			return false;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			着手し、ひっくり返した位置を変更履歴に積みます
		///	@fn				int Apply(int at, int color, int stack)
		///	@param[in]		at			着手位置
		///	@param[in]		color			手番
		///	@param[in]		stack			変更履歴の先頭
		///	@return			積んだあとの変更履歴の先頭
		////////////////////////////////////////////////////////////////////////////////
		private int Apply(int at, int color, int stack)
		{
			for (var d = 0; d < this._steps.Length; d++)
			{
				int step = this._steps[d];
				int index = at + step;
				if (this._board[index] != 3 - color) continue;
				while (this._board[index] == 3 - color) index += step;
				if (this._board[index] != color) continue;
				for (index -= step; index != at; index -= step)
				{
					this._undo[stack++] = index;
					this._board[index] = color;
				}
			}
			this._board[at] = color;
			return stack;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			着手と反転位置を元に戻します
		///	@fn				void Undo(int at, int opponent, int start, int end)
		///	@param[in]		at			着手位置
		///	@param[in]		opponent		相手色
		///	@param[in]		start			変更履歴の開始位置
		///	@param[in]		end			変更履歴の終了位置
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		private void Undo(int at, int opponent, int start, int end)
		{
			for (var i = start; i < end; i++) this._board[this._undo[i]] = opponent;
			this._board[at] = ReversiConst.REVERSI_STS_NONE;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			内部節点の手を軽い優先順位で並べます
		///	@fn				void OrderMoves(int[] moves, int count)
		///	@param[in,out]	moves			手の配列
		///	@param[in]		count			手の数
		///	@return			ありません
		////////////////////////////////////////////////////////////////////////////////
		private void OrderMoves(int[] moves, int count)
		{
			for (var i = 1; i < count; i++)
			{
				int value = moves[i];
				int rank = this.MoveRank(value);
				int j = i - 1;
				while (j >= 0 && this.MoveRank(moves[j]) > rank) { moves[j + 1] = moves[j]; j--; }
				moves[j + 1] = value;
			}
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			手の位置に応じた探索優先順位を返します
		///	@fn				int MoveRank(int at)
		///	@param[in]		at			盤上の位置
		///	@return			角、通常、空いた角の隣の順の順位
		////////////////////////////////////////////////////////////////////////////////
		private int MoveRank(int at)
		{
			for (var i = 0; i < this._corners.Length; i++)
			{
				int corner = this._corners[i], down = this._inward[i * 2], side = this._inward[i * 2 + 1];
				if (at == corner) return 0;
				if (this._board[corner] == ReversiConst.REVERSI_STS_NONE && (at == corner + down || at == corner + side || at == corner + down + side)) return 2;
			}
			return 1;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			局面の静的評価値を返します
		///	@fn				int Evaluate(int color, int mobility)
		///	@param[in]		color			評価する側
		///	@param[in]		mobility		置けるマスの数の差
		///	@return			評価する側から見た評価値
		////////////////////////////////////////////////////////////////////////////////
		private int Evaluate(int color, int mobility)
		{
			int score = mobility * MobilityValue;
			for (var i = 0; i < this._corners.Length; i++)
			{
				int corner = this._corners[i], down = this._inward[i * 2], side = this._inward[i * 2 + 1];
				if (this._board[corner] != ReversiConst.REVERSI_STS_NONE) score += this.Sign(corner, color) * (CornerValue * this._size / 8);
				else score -= this.Sign(corner + down + side, color) * XSquarePenalty + (this.Sign(corner + down, color) + this.Sign(corner + side, color)) * CSquarePenalty;
			}
			for (var row = 1; row <= this._size; row++)
			{
				for (var at = row * this._width + 1; at <= row * this._width + this._size; at++)
				{
					this._tries++;
					if (this._board[at] == ReversiConst.REVERSI_STS_NONE) continue;
					for (var d = 0; d < this._steps.Length; d++)
					{
						if (this._board[at + this._steps[d]] != ReversiConst.REVERSI_STS_NONE) continue;
						score -= this.Sign(at, color) * FrontierPenalty;
						break;
					}
				}
			}
			return score;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			マスのコマがどちらのものか返します
		///	@fn				int Sign(int at, int color)
		///	@param[in]		at			盤上の位置
		///	@param[in]		color			評価する側
		///	@return			評価する側なら1、相手なら-1、空きなら0
		////////////////////////////////////////////////////////////////////////////////
		private int Sign(int at, int color)
		{
			int stone = this._board[at];
			return stone == ReversiConst.REVERSI_STS_NONE ? 0 : stone == color ? 1 : -1;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			マスの番号を番兵を含む盤の位置にします
		///	@fn				int ToIndex(int square)
		///	@param[in]		square			Y座標 * マス数 + X座標
		///	@return			盤上の位置
		////////////////////////////////////////////////////////////////////////////////
		private int ToIndex(int square)
		{
			return (square / this._size + 1) * this._width + square % this._size + 1;
		}

		////////////////////////////////////////////////////////////////////////////////
		///	@brief			終局の石差を評価値へ変換します
		///	@fn				int TerminalScore(int color)
		///	@param[in]		color			評価する側
		///	@return			終局評価値
		////////////////////////////////////////////////////////////////////////////////
		private int TerminalScore(int color)
		{
			int difference = 0;
			for (var i = 0; i < this._size * this._size; i++) difference += this.Sign(this.ToIndex(i), color);
			return difference * TerminalValue;
		}
	}
}
