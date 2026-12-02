using System;
using System.Collections.Generic;
using System.Linq;

namespace Zizo.Reversi
{
    /*
    リバーシの基本ルール。ReversiBoard だけで動くため、CPUを使わないゲームでも単体で使える。
    自分の石で挟んだ間の石は、誰の石でも全て裏返す（3人以上でも同じ）。
    CPUの探索も同じルール（このクラス）で先読みする。

    盤面の形や初期配置はゲーム側で決める。このクラスは、渡された盤面と人数で始められるかを判定する。

    // 使い方
    ReversiBoard board = ...; // ゲーム側で、壁と初期配置の石を置いた盤面を作る
    ReversiStartCheck startCheck = ReversiRules.CheckStart(board, playerCount: 2);
    if (!startCheck.CanStart)
        return; // startCheck.Error で理由がわかる

    // 手番を進める。startPlayer から手番の順に調べ、最初に打てるプレイヤーを返す
    ReversiTurn turn = ReversiRules.FindNextTurn(board, startPlayer: 0, playerCount: 2);
    while (!turn.IsGameOver)
    {
        // ReversiPosition move = ...; // turn.Player の手を決める
        ReversiRules.PlaceStone(board, move.X, move.Y, turn.Player);

        int nextPlayer = ReversiRules.GetNextPlayer(turn.Player, playerCount: 2);
        turn = ReversiRules.FindNextTurn(board, nextPlayer, playerCount: 2);
    }

    // 手番の順番を変える場合（二手連続など）は、ReversiTurnOrder を渡し、手番の通し番号で進める
    var turnOrder = new ReversiTurnOrder(playerCount: 2, turnNumber => turnNumber / 2 % 2);
    ReversiTurn turn = ReversiRules.FindNextTurn(board, startTurnNumber: 0, turnOrder);
    while (!turn.IsGameOver)
    {
        // ReversiPosition move = ...; // turn.Player の手を決める
        ReversiRules.PlaceStone(board, move.X, move.Y, turn.Player);
        turn = ReversiRules.FindNextTurn(board, turn.TurnNumber + 1, turnOrder);
    }

    // 石が0個になったプレイヤーは二度と打てない（以降ずっとパスになる）。パスの表示を省く時などに使う
    bool isEliminated = ReversiRules.IsEliminated(board, player: 2);

    // 結果を集計する（[プレイヤー番号] → 石数と順位）
    IReadOnlyList<ReversiPlayerResult> results = ReversiRules.GetPlayerResults(board, playerCount: 2);

    // 少ない方が勝ちルールの時は、options を渡すと石の少ない順の順位になる
    IReadOnlyList<ReversiPlayerResult> results = ReversiRules.GetPlayerResults(board, playerCount: 2, options);

    // 特殊ルール（接地ルールなど）を使う場合は、ReversiRuleOptions を最後の引数に渡す（省略時は通常のリバーシ）
    // 対局中は、全ての呼び出しと CPU の探索に同じものを渡すこと
    var options = new ReversiRuleOptions(mustGround: true);
    ReversiTurn turn = ReversiRules.FindNextTurn(board, startPlayer: 0, playerCount: 2, options);
    ReversiRules.PlaceStone(board, move.X, move.Y, turn.Player, options);

    // 連鎖ルールの時は、裏返った石からも挟んで裏返す（PlaceStone() の flipPositions には連鎖で裏返した石も入る）
    // 何段目の連鎖で裏返ったかを知りたい場合（連鎖の演出などに使う）は、flipChainSteps を受け取る方を使う
    var options = new ReversiRuleOptions(rensaFlip: true);
    ReversiRules.PlaceStone(board, move.X, move.Y, turn.Player, out flipPositions, out flipChainSteps, out falls, options);

    // 消滅ルール（ReversiRuleOptions.BanishMode）の時に、置くと消える石を知りたい場合（消える演出などに使う）
    // GetFlipPositions() / PlaceStone() の flipPositions には、裏返る石と消える石の両方が入る
    IReadOnlyList<ReversiPosition> banishPositions = ReversiRules.GetBanishPositions(board, move.X, move.Y, turn.Player, options);

    // ループ盤ルールの時は、盤面の端と端がつながる（端を越えて挟める）
    var options = new ReversiRuleOptions(loopBoard: true);

    // 落下ルールの時に、裏返した石と落ちた石を知りたい場合（落ちる演出などに使う）
    ReversiRules.PlaceStone(board, move.X, move.Y, turn.Player, out flipPositions, out falls, options);
    */
    public static class ReversiRules
    {
        private const int MinPlayerCount = 2;

        // CollectFalls() で、今の石が落ちる先がない（下に空きマスがない）ことを表す
        private const int NoLandingCell = -1;

        // FlipFrom() で、その方向に消す石がないことを表す
        private const int NoBanishIndex = -1;

        // ランダム1個消滅ルールで、消す石を盤面から決めるためのハッシュ（FNV-1a）の定数
        private const uint BanishHashOffsetBasis = 2166136261;
        private const uint BanishHashPrime = 16777619;

        // ハッシュの値を混ぜて、方向ごとに偏りのない値にするための定数（MurmurHash3 の fmix32）
        private const uint BanishMixMultiplier1 = 0x85EBCA6B;
        private const uint BanishMixMultiplier2 = 0xC2B2AE35;
        private const int BanishMixShift1 = 16;
        private const int BanishMixShift2 = 13;

        public static bool CanPlace(
            ReversiBoard board,
            int x,
            int y,
            int player,
            ReversiRuleOptions options = null
        )
        {
            ValidateBoard(board);
            int[] cells = board.RawCells;
            ReversiBoardTopology topology = GetTopology(board, options);
            return CanPlace(cells, topology, board.ToCellIndex(x, y), player, MustGround(options));
        }

        // 打てるマスの一覧（左上から行ごとの順）。打てない場合は空
        public static IReadOnlyList<ReversiPosition> GetLegalMoves(
            ReversiBoard board,
            int player,
            ReversiRuleOptions options = null
        )
        {
            ValidateBoard(board);
            int[] cells = board.RawCells;
            ReversiBoardTopology topology = GetTopology(board, options);
            bool mustGround = MustGround(options);
            var moves = new List<ReversiPosition>();
            for (int cell = 0; cell < cells.Length; cell++)
            {
                if (CanPlace(cells, topology, cell, player, mustGround))
                    moves.Add(ToPosition(board, cell));
            }
            return moves;
        }

        public static bool HasAnyMove(
            ReversiBoard board,
            int player,
            ReversiRuleOptions options = null
        )
        {
            ValidateBoard(board);
            return HasAnyMove(
                board.RawCells,
                GetTopology(board, options),
                player,
                MustGround(options)
            );
        }

        // 脱落したか（盤面に自分の石が1つもないか）
        // 打つには自分の石で挟む必要があるため、石が0個のプレイヤーは、どの特殊ルールでも二度と打てない
        // 以降はずっとパスになるため、3人以上の対局で、パスの表示や待ち時間を省きたい時などに使う
        // 盤面だけで判定するため、盤面を戻した（Undoした）場合は、脱落していないことになる
        public static bool IsEliminated(ReversiBoard board, int player)
        {
            ValidateBoard(board);
            return board.CountCells(player) == 0;
        }

        // 置いた時に裏返るマスの一覧（置く前に調べる）。置けない場合は空
        // 消滅ルールの時は、裏返るマスと消えるマスの両方が入る（消えるマスは GetBanishPositions() で分かる。ReversiBanishMode.All なら全て消える）
        // 連鎖ルールの時は、連鎖で裏返るマスも入る
        // 置くのと同時に裏返したマスを知りたい場合は、PlaceStone() の flipPositions を使う
        public static IReadOnlyList<ReversiPosition> GetFlipPositions(
            ReversiBoard board,
            int x,
            int y,
            int player,
            ReversiRuleOptions options = null
        )
        {
            if (
                !PlaceStoneOnCopy(
                    board,
                    x,
                    y,
                    player,
                    options,
                    out _,
                    out ReversiUndoStack undoStack
                )
            )
                return Array.Empty<ReversiPosition>();
            return ToFlipPositions(board, undoStack);
        }

        // 置いた時に消えるマスの一覧（置く前に調べる）。GetFlipPositions() のうち、裏返らずに消えるマスを同じ順に並べたもの
        // 消滅ルール（ReversiRuleOptions.BanishMode）でない場合や、置けない場合は空
        public static IReadOnlyList<ReversiPosition> GetBanishPositions(
            ReversiBoard board,
            int x,
            int y,
            int player,
            ReversiRuleOptions options = null
        )
        {
            ValidateBoard(board);
            var banishPositions = new List<ReversiPosition>();
            if (BanishMode(options) == ReversiBanishMode.None)
                return banishPositions;
            if (
                !PlaceStoneOnCopy(
                    board,
                    x,
                    y,
                    player,
                    options,
                    out int[] cells,
                    out ReversiUndoStack undoStack
                )
            )
                return banishPositions;

            // 空きマスになったマスを集める（最後に積んだのは置いたマスなので除く）
            for (int index = 0; index < undoStack.Count - 1; index++)
            {
                int changedCell = undoStack.GetChangedCell(index);
                if (cells[changedCell] == ReversiBoard.Empty)
                    banishPositions.Add(ToPosition(board, changedCell));
            }
            return banishPositions;
        }

        // 盤面のコピー（cells）に実際に石を置いて、変更したマスを undoStack に積む（置く前に調べる用。board は変更しない）
        // 置いた時と同じ処理で調べるため、特殊ルール（連鎖・消滅・ループ盤など）の結果も、実際に置いた時と食い違わない
        // 落下ルールでも、石は落とさない（裏返す・消すマスは、落ちる前の位置で返すため）
        // 置けない場合は false を返す（cells と undoStack は null になる）
        private static bool PlaceStoneOnCopy(
            ReversiBoard board,
            int x,
            int y,
            int player,
            ReversiRuleOptions options,
            out int[] cells,
            out ReversiUndoStack undoStack
        )
        {
            ValidateBoard(board);
            ReversiBoardTopology topology = GetTopology(board, options);
            int cell = board.ToCellIndex(x, y);
            // 置けるかは元の盤面で調べ、置ける時だけコピーする（置けないマスを調べる時に、メモリを確保しないように）
            if (!CanPlace(board.RawCells, topology, cell, player, MustGround(options)))
            {
                cells = null;
                undoStack = null;
                return false;
            }

            cells = board.CopyCells();
            undoStack = new ReversiUndoStack();
            PlaceStone(
                cells,
                topology,
                cell,
                player,
                undoStack,
                BanishMode(options),
                RensaFlip(options)
            );
            return true;
        }

        // 石を置いて裏返す。置けない場合は何もせずfalseを返す
        public static bool PlaceStone(
            ReversiBoard board,
            int x,
            int y,
            int player,
            ReversiRuleOptions options = null
        ) => PlaceStone(board, x, y, player, out _, out _, options);

        // 石を置いて裏返し、裏返したマスの一覧（GetFlipPositions() と同じ順）を flipPositions に返す
        // 消滅ルールの時は、挟んだ石を消し、消したマスも flipPositions に返す（どれを消したかは、置く前に GetBanishPositions() で分かる）
        // 落下ルールの時は石も落とす（flipPositions は落ちる前の位置。落ちた石も知りたい場合は、falls を受け取る方を使う）
        // 置けない場合は何もせずfalseを返し、flipPositions は空になる
        public static bool PlaceStone(
            ReversiBoard board,
            int x,
            int y,
            int player,
            out IReadOnlyList<ReversiPosition> flipPositions,
            ReversiRuleOptions options = null
        ) => PlaceStone(board, x, y, player, out flipPositions, out _, options);

        // 石を置いて裏返す（消滅ルールの時は消す）。落下ルールでも、石は落とさない
        private static bool PlaceStoneWithoutGravity(
            ReversiBoard board,
            int x,
            int y,
            int player,
            out IReadOnlyList<ReversiPosition> flipPositions,
            out IReadOnlyList<int> flipChainSteps,
            ReversiRuleOptions options
        )
        {
            ValidateBoard(board);
            int[] cells = board.RawCells;
            ReversiBoardTopology topology = GetTopology(board, options);
            int cell = board.ToCellIndex(x, y);
            if (!CanPlace(cells, topology, cell, player, MustGround(options)))
            {
                flipPositions = Array.Empty<ReversiPosition>();
                flipChainSteps = Array.Empty<int>();
                return false;
            }

            var undoStack = new ReversiUndoStack();
            var chainSteps = new List<int>();
            PlaceStone(
                cells,
                topology,
                cell,
                player,
                undoStack,
                BanishMode(options),
                RensaFlip(options),
                chainSteps
            );
            flipPositions = ToFlipPositions(board, undoStack);
            flipChainSteps = chainSteps;
            return true;
        }

        // 石を置いて裏返し（消滅ルールの時は消し）、落下ルールの時は石を落とす
        // flipPositions: 裏返した（消した）マスの一覧。落ちる前の位置
        // falls: 落ちた石の一覧（落とした順）。落下ルールでない場合は空
        // 置けない場合は何もせずfalseを返し、flipPositions と falls は空になる
        public static bool PlaceStone(
            ReversiBoard board,
            int x,
            int y,
            int player,
            out IReadOnlyList<ReversiPosition> flipPositions,
            out IReadOnlyList<ReversiStoneFall> falls,
            ReversiRuleOptions options = null
        ) => PlaceStone(board, x, y, player, out flipPositions, out _, out falls, options);

        // 上と同じ。連鎖ルールの時に、裏返した石がそれぞれ何段目の連鎖で裏返ったかも flipChainSteps に返す（連鎖の演出などに使う）
        // flipChainSteps[i]: flipPositions[i] の石が裏返った連鎖の段目。0 は置いた石で挟んだ石、1 はその石で挟んだ石、…
        // 前から順に、段目が同じか大きくなるように並んでいる。連鎖ルールでない場合は全て 0
        public static bool PlaceStone(
            ReversiBoard board,
            int x,
            int y,
            int player,
            out IReadOnlyList<ReversiPosition> flipPositions,
            out IReadOnlyList<int> flipChainSteps,
            out IReadOnlyList<ReversiStoneFall> falls,
            ReversiRuleOptions options = null
        )
        {
            if (
                !PlaceStoneWithoutGravity(
                    board,
                    x,
                    y,
                    player,
                    out flipPositions,
                    out flipChainSteps,
                    options
                )
            )
            {
                falls = Array.Empty<ReversiStoneFall>();
                return false;
            }

            falls = GravityFall(options) ? ApplyGravity(board) : Array.Empty<ReversiStoneFall>();
            return true;
        }

        // 真下が空きマスの石を、盤外・壁・石の上まで落とし、落ちた石の一覧（落とした順）を返す
        // 落下ルールの時に、ゲーム側で石を消した後などに呼ぶ（PlaceStone() は自動で落とすため、呼ばなくてよい）
        public static IReadOnlyList<ReversiStoneFall> ApplyGravity(ReversiBoard board)
        {
            ValidateBoard(board);
            int[] cells = board.RawCells;
            var fallBuffer = new int[cells.Length * 2];
            int fallCount = CollectFalls(cells, board.Width, fallBuffer);
            var falls = new ReversiStoneFall[fallCount];
            for (int fallIndex = 0; fallIndex < fallCount; fallIndex++)
            {
                int from = fallBuffer[fallIndex * 2];
                int to = fallBuffer[fallIndex * 2 + 1];
                cells[to] = cells[from];
                cells[from] = ReversiBoard.Empty;
                falls[fallIndex] = new ReversiStoneFall(
                    ToPosition(board, from),
                    ToPosition(board, to)
                );
            }
            return falls;
        }

        // 対局を始められるか。始められない場合は理由を返す
        // 人数 → 石の番号 → 全員が最初から打てるか、の順に調べ、最初に見つかった理由を返す
        // 対局を始める前にこれで確認しておけば、FindNextTurn() や CPU の探索が例外を投げることはない
        // 接地ルールの時も、初期配置の石が接地しているかは調べない（初期配置はゲーム側で決める）
        public static ReversiStartCheck CheckStart(
            ReversiBoard board,
            int playerCount,
            ReversiRuleOptions options = null
        )
        {
            ValidateBoard(board);
            if (playerCount < MinPlayerCount)
                return new ReversiStartCheck(ReversiStartError.InvalidPlayerCount);

            int[] cells = board.RawCells;
            if (HasInvalidStone(cells, playerCount))
                return new ReversiStartCheck(ReversiStartError.InvalidStone);

            ReversiBoardTopology topology = GetTopology(board, options);
            bool mustGround = MustGround(options);
            int[] playersWithoutMove = Enumerable
                .Range(0, playerCount)
                .Where(player => !HasAnyMove(cells, topology, player, mustGround))
                .ToArray();
            return playersWithoutMove.Length > 0
                ? new ReversiStartCheck(ReversiStartError.PlayerCannotMove, playersWithoutMove)
                : new ReversiStartCheck(ReversiStartError.None);
        }

        // 手番は player → player + 1 → … → playerCount - 1 → 0 の順に回る
        public static int GetNextPlayer(int player, int playerCount) => (player + 1) % playerCount;

        // startPlayer から手番の順に調べ、最初に打てるプレイヤーを返す（startPlayer 自身も調べる）
        // 打てる手がないプレイヤーはパスとし、全員が続けてパスしたら終局とする
        public static ReversiTurn FindNextTurn(
            ReversiBoard board,
            int startPlayer,
            int playerCount,
            ReversiRuleOptions options = null
        )
        {
            ValidateBoard(board);
            ValidatePlayer(startPlayer, playerCount);
            return FindNextTurn(
                board,
                startPlayer,
                ReversiTurnOrder.Rotation(playerCount),
                options
            );
        }

        // 通し番号 startTurnNumber の手番から turnOrder の順に調べ、最初に打てる手番を返す（startTurnNumber 自身も調べる）
        // 打てる手がないプレイヤーはパスとし、全員が続けてパスしたら終局とする
        // turnOrder の手番の数の上限（EndTurnNumber）に達したら、打てるプレイヤーがいても終局とする
        // （TurnNumber は EndTurnNumber になる。startTurnNumber が EndTurnNumber より大きい場合は startTurnNumber のまま）
        public static ReversiTurn FindNextTurn(
            ReversiBoard board,
            int startTurnNumber,
            ReversiTurnOrder turnOrder,
            ReversiRuleOptions options = null
        )
        {
            ValidateBoard(board);
            ValidateTurnOrder(turnOrder);
            ReversiTurnOrder.ValidateTurnNumber(startTurnNumber);

            int[] cells = board.RawCells;
            ReversiBoardTopology topology = GetTopology(board, options);
            bool mustGround = MustGround(options);
            var passedPlayers = new List<int>();
            var passTracker = new ReversiPassTracker(turnOrder.PlayerCount);
            for (int turnNumber = startTurnNumber; ; turnNumber++)
            {
                if (turnOrder.IsEnded(turnNumber))
                    return new ReversiTurn(ReversiTurn.NoPlayer, turnNumber, passedPlayers);

                int player = turnOrder.GetPlayer(turnNumber);
                if (HasAnyMove(cells, topology, player, mustGround))
                    return new ReversiTurn(player, turnNumber, passedPlayers);

                passedPlayers.Add(player);
                if (passTracker.AddPass(player))
                    return new ReversiTurn(ReversiTurn.NoPlayer, turnNumber + 1, passedPlayers);
            }
        }

        // [プレイヤー番号] → 石数と順位。勝敗の扱いはゲームごとに決めること
        // 少ない方が勝ちルールの時は、石の少ないプレイヤーほど上の順位になる
        public static IReadOnlyList<ReversiPlayerResult> GetPlayerResults(
            ReversiBoard board,
            int playerCount,
            ReversiRuleOptions options = null
        )
        {
            ValidateBoard(board);
            int[] stoneCounts = Enumerable
                .Range(0, playerCount)
                .Select(player => board.CountCells(player))
                .ToArray();

            bool lessWin = LessWin(options);
            return Enumerable
                .Range(0, playerCount)
                .Select(player => new ReversiPlayerResult(
                    player,
                    stoneCounts[player],
                    stoneCounts.Count(stoneCount =>
                        lessWin
                            ? stoneCount < stoneCounts[player]
                            : stoneCount > stoneCounts[player]
                    ) + 1
                ))
                .ToArray();
        }

        // 盤面が null の場合は例外を投げる（呼び出し方の誤り）
        internal static void ValidateBoard(ReversiBoard board)
        {
            if (board == null)
                throw new ArgumentNullException(nameof(board));
        }

        // playerCount 以上の番号の石があるか
        internal static bool HasInvalidStone(int[] cells, int playerCount) =>
            cells.Any(cell => cell >= playerCount);

        internal static void ValidateTurnOrder(ReversiTurnOrder turnOrder)
        {
            if (turnOrder == null)
                throw new ArgumentNullException(nameof(turnOrder));
        }

        internal static void ValidatePlayer(int player, int playerCount)
        {
            if (playerCount < MinPlayerCount)
                throw new ArgumentOutOfRangeException(
                    nameof(playerCount),
                    "playerCount must be 2 or more"
                );
            if (player < 0 || player >= playerCount)
                throw new ArgumentOutOfRangeException(
                    nameof(player),
                    "player must be 0 to playerCount - 1"
                );
        }

        // options が null の場合は、特殊ルールなしとして扱う
        internal static bool MustGround(ReversiRuleOptions options) =>
            options != null && options.MustGround;

        internal static ReversiBanishMode BanishMode(ReversiRuleOptions options) =>
            options?.BanishMode ?? ReversiBanishMode.None;

        internal static bool GravityFall(ReversiRuleOptions options) =>
            options != null && options.GravityFall;

        internal static bool LessWin(ReversiRuleOptions options) =>
            options != null && options.LessWin;

        internal static bool LoopBoard(ReversiRuleOptions options) =>
            options != null && options.LoopBoard;

        internal static bool RensaFlip(ReversiRuleOptions options) =>
            options != null && options.RensaFlip;

        // 特殊ルールに合わせたマスのつながり（ループ盤の時は、端と端がつながる）
        internal static ReversiBoardTopology GetTopology(
            ReversiBoard board,
            ReversiRuleOptions options
        ) => board.GetTopology(LoopBoard(options));

        // 落下ルールで落とす石を、落とす順に (落ちる前のマス, 落ちた後のマス) の組で fallBuffer に入れ、組の数を返す
        // fallBuffer は cells.Length * 2 以上の長さにすること。盤面は変更しない
        // 列ごとに下の石から順に、その下の一番下の空きマス（壁・石の上、または盤面の一番下）へ落とす
        // 前から順に1組ずつ盤面へ反映すれば、落ちる先は必ず空きマスになっている
        internal static int CollectFalls(int[] cells, int width, int[] fallBuffer)
        {
            int height = cells.Length / width;
            int fallCount = 0;
            for (int x = 0; x < width; x++)
            {
                // 今の石が落ちる先。下に空きマスがない場合は NoLandingCell
                int landingCell = NoLandingCell;
                for (int y = height - 1; y >= 0; y--)
                {
                    int cell = y * width + x;
                    int value = cells[cell];
                    if (value == ReversiBoard.Wall)
                    {
                        landingCell = NoLandingCell;
                    }
                    else if (value == ReversiBoard.Empty)
                    {
                        if (landingCell == NoLandingCell)
                            landingCell = cell;
                    }
                    else if (landingCell != NoLandingCell)
                    {
                        fallBuffer[fallCount * 2] = cell;
                        fallBuffer[fallCount * 2 + 1] = landingCell;
                        fallCount++;
                        // 落ちた石の1つ上が、次に落ちる先になる（今の石があったマスまでは、全て空きマスになっている）
                        landingCell -= width;
                    }
                }
            }
            return fallCount;
        }

        // 接地ルールで置けるマスか。真下のマスが盤外・壁（隣のマスがない）か、石のマスなら接地している
        // ループ盤でも、一番下の行の下は盤外として扱う
        internal static bool IsGrounded(int[] cells, ReversiBoardTopology topology, int cell)
        {
            int below = topology.GetBelow(cell);
            return below == ReversiBoardTopology.NoNeighbor || cells[below] >= 0;
        }

        // 特殊ルールも含めて、打てるか。mustGround: 接地ルールか（MustGround() の値）
        internal static bool CanPlace(
            int[] cells,
            ReversiBoardTopology topology,
            int cell,
            int player,
            bool mustGround
        ) =>
            (!mustGround || IsGrounded(cells, topology, cell))
            && CanPlace(cells, topology, cell, player);

        // 通常のリバーシのルールで、打てるか（挟んで裏返せるか）。特殊ルールは考えない
        internal static bool CanPlace(
            int[] cells,
            ReversiBoardTopology topology,
            int cell,
            int player
        )
        {
            if (cells[cell] != ReversiBoard.Empty)
                return false;

            for (int direction = 0; direction < ReversiBoardTopology.DirectionCount; direction++)
            {
                if (CountFlipsInDirection(cells, topology, cell, direction, player) > 0)
                    return true;
            }
            return false;
        }

        // そのマスに打てるプレイヤーを、ビットの集合で返す（ビット p が立っていれば、プレイヤー p が打てる）
        // 各方向を1回たどるだけで全員分を調べられるため、プレイヤーごとに CanPlace() を呼ぶより速い
        // ある方向で打てるのは、隣の石の持ち主以外で、その先の続いた石の中に自分の石があるプレイヤー
        // 特殊ルールは考えないため、接地ルールの時は呼び出し側で IsGrounded() も確認すること
        internal static long GetPlaceablePlayers(
            int[] cells,
            ReversiBoardTopology topology,
            int cell,
            long allPlayers
        )
        {
            if (cells[cell] != ReversiBoard.Empty)
                return 0;

            long placeablePlayers = 0;
            for (int direction = 0; direction < ReversiBoardTopology.DirectionCount; direction++)
            {
                int current = topology.GetNeighbor(cell, direction);
                if (current == ReversiBoardTopology.NoNeighbor || cells[current] < 0)
                    continue;

                int adjacentOwner = cells[current];
                long ownersBeyond = 0;
                current = topology.GetNeighbor(current, direction);
                while (current != ReversiBoardTopology.NoNeighbor && cells[current] >= 0)
                {
                    ownersBeyond |= 1L << cells[current];
                    current = topology.GetNeighbor(current, direction);
                }

                placeablePlayers |= ownersBeyond & ~(1L << adjacentOwner);
                if (placeablePlayers == allPlayers)
                    break;
            }
            return placeablePlayers;
        }

        // 石を置いて裏返す。変更前の値は undoStack に積む（裏返したマス → 置いたマスの順。同じマスは1回だけ積む）
        // banishMode: 消滅ルールの消し方（BanishMode() の値）。消す石は、裏返さずに空きマスにする
        // rensaFlip: 連鎖ルールか（RensaFlip() の値）。連鎖ルールの時は、裏返した石からも挟んで裏返す（裏返る石がなくなるまで）
        // flipChainSteps: null でなければ、裏返した石ごとに、何段目の連鎖で裏返ったか（0 = 置いた石で挟んだ石）を積んだ順に追加する
        internal static void PlaceStone(
            int[] cells,
            ReversiBoardTopology topology,
            int cell,
            int player,
            ReversiUndoStack undoStack,
            ReversiBanishMode banishMode,
            bool rensaFlip = false,
            List<int> flipChainSteps = null
        )
        {
            // 置いた石も、連鎖で挟む側の石になるため、先に置く（履歴には最後に積む）
            int previousValue = cells[cell];
            cells[cell] = player;

            int firstFlipIndex = undoStack.Count;
            FlipFrom(cells, topology, cell, player, undoStack, banishMode);
            AddChainSteps(flipChainSteps, undoStack.Count - firstFlipIndex, chainStep: 0);

            // 裏返した石を、積んだ順に挟む側として調べる。新しく裏返した石も後ろに積まれるため、連鎖が終わるまで続く
            // 裏返す石は増える一方なので、調べる順番によらず、最後の盤面は同じになる
            // 消した石は空きマスになっているため、連鎖しない（ReversiBanishMode.All の時は全て消すため、連鎖しない）
            if (rensaFlip)
            {
                for (int index = firstFlipIndex; index < undoStack.Count; index++)
                {
                    int flippedCell = undoStack.GetChangedCell(index);
                    if (cells[flippedCell] != player)
                        continue;
                    FlipFrom(cells, topology, flippedCell, player, undoStack, banishMode);
                    // この石で挟んだ石は、この石の1つ後の段目で裏返ったことになる
                    if (flipChainSteps != null)
                        AddChainSteps(
                            flipChainSteps,
                            undoStack.Count - firstFlipIndex,
                            flipChainSteps[index - firstFlipIndex] + 1
                        );
                }
            }

            undoStack.Push(cell, previousValue);
        }

        // flipChainSteps の数が flipCount になるまで、chainStep を追加する（null の場合は何もしない）
        private static void AddChainSteps(List<int> flipChainSteps, int flipCount, int chainStep)
        {
            if (flipChainSteps == null)
                return;
            while (flipChainSteps.Count < flipCount)
            {
                flipChainSteps.Add(chainStep);
            }
        }

        // origin の石で挟んだ石を裏返す（消滅ルールの時は、banishMode に応じて消す）。origin には player の石が置かれていること
        // 裏返す石は今の盤面で決めるため、先に全ての方向の数を数えてから裏返す
        // （ループ盤では、別の方向で同じ石を挟むことがあり、先に裏返すと後の方向の数が変わってしまうため）
        private static void FlipFrom(
            int[] cells,
            ReversiBoardTopology topology,
            int origin,
            int player,
            ReversiUndoStack undoStack,
            ReversiBanishMode banishMode
        )
        {
            Span<int> flipCounts = stackalloc int[ReversiBoardTopology.DirectionCount];
            int totalFlipCount = 0;
            for (int direction = 0; direction < ReversiBoardTopology.DirectionCount; direction++)
            {
                flipCounts[direction] = CountFlipsInDirection(
                    cells,
                    topology,
                    origin,
                    direction,
                    player
                );
                totalFlipCount += flipCounts[direction];
            }
            // 連鎖ルールでは裏返した石ごとに呼ばれ、挟む石がないことも多いため、何もしない場合はすぐ戻る
            if (totalFlipCount == 0)
                return;

            // ランダム1個消滅ルールの時に、消す石を決める元の値。裏返す前の盤面から決める
            // 盤面全体から計算するため、挟む石がある時だけ計算する
            uint banishSeed =
                banishMode == ReversiBanishMode.Random ? GetBanishSeed(cells, origin, player) : 0;
            for (int direction = 0; direction < ReversiBoardTopology.DirectionCount; direction++)
            {
                int flipCount = flipCounts[direction];
                if (flipCount == 0)
                    continue;

                int banishIndex = GetBanishIndex(banishMode, flipCount, banishSeed, direction);
                int current = origin;
                for (int flipped = 0; flipped < flipCount; flipped++)
                {
                    current = topology.GetNeighbor(current, direction);
                    // 別の方向で、既に裏返した（消した）石。挟まれる石は自分の石でも空きマスでもないため、そうなっていれば変更済み
                    if (cells[current] == player || cells[current] == ReversiBoard.Empty)
                        continue;
                    undoStack.Push(current, cells[current]);
                    bool isBanished = banishMode == ReversiBanishMode.All || flipped == banishIndex;
                    cells[current] = isBanished ? ReversiBoard.Empty : player;
                }
            }
        }

        // 1つの方向で挟んだ石のうち、消す石が origin から何個目（0始まり）か。全て消す・消さない場合は NoBanishIndex
        private static int GetBanishIndex(
            ReversiBanishMode banishMode,
            int flipCount,
            uint banishSeed,
            int direction
        ) =>
            banishMode switch
            {
                ReversiBanishMode.Adjacent => 0,
                ReversiBanishMode.Random => (int)(
                    MixBanishHash(banishSeed + (uint)direction) % (uint)flipCount
                ),
                _ => NoBanishIndex,
            };

        // ランダム1個消滅ルールで、消す石を決める元の値。盤面・置いたマス・プレイヤーから決まるハッシュ
        // 乱数を使わないため、同じ盤面で同じ手を打てば、CPUの先読みでも実際の対局でも、必ず同じ石が消える
        private static uint GetBanishSeed(int[] cells, int origin, int player)
        {
            uint hash = BanishHashOffsetBasis;
            foreach (int cellValue in cells)
            {
                hash = (hash ^ (uint)cellValue) * BanishHashPrime;
            }
            hash = (hash ^ (uint)origin) * BanishHashPrime;
            hash = (hash ^ (uint)player) * BanishHashPrime;
            return hash;
        }

        // 近い値（方向だけ違う値など）からでも、ばらばらな値になるように混ぜる
        private static uint MixBanishHash(uint value)
        {
            value ^= value >> BanishMixShift1;
            value *= BanishMixMultiplier1;
            value ^= value >> BanishMixShift2;
            value *= BanishMixMultiplier2;
            value ^= value >> BanishMixShift1;
            return value;
        }

        private static bool HasAnyMove(
            int[] cells,
            ReversiBoardTopology topology,
            int player,
            bool mustGround
        )
        {
            for (int cell = 0; cell < cells.Length; cell++)
            {
                if (CanPlace(cells, topology, cell, player, mustGround))
                    return true;
            }
            return false;
        }

        // 指定方向に裏返せる石の数。自分の石で挟めない場合は0
        // ループ盤で一周して cell 自身に戻った場合は、挟めないものとする（自分の石だけで挟んだことにしない）
        private static int CountFlipsInDirection(
            int[] cells,
            ReversiBoardTopology topology,
            int cell,
            int direction,
            int player
        )
        {
            int count = 0;
            int current = topology.GetNeighbor(cell, direction);
            while (current != ReversiBoardTopology.NoNeighbor && cells[current] >= 0)
            {
                if (current == cell)
                    return 0;
                if (cells[current] == player)
                    return count;

                count++;
                current = topology.GetNeighbor(current, direction);
            }
            return 0;
        }

        // PlaceStone() で積んだ変更から、裏返したマスを取り出す（最後に積んだのは置いたマスなので除く）
        private static IReadOnlyList<ReversiPosition> ToFlipPositions(
            ReversiBoard board,
            ReversiUndoStack undoStack
        )
        {
            int flipCount = undoStack.Count - 1;
            var flipPositions = new ReversiPosition[flipCount];
            for (int index = 0; index < flipCount; index++)
            {
                flipPositions[index] = ToPosition(board, undoStack.GetChangedCell(index));
            }
            return flipPositions;
        }

        private static ReversiPosition ToPosition(ReversiBoard board, int cell) =>
            new(cell % board.Width, cell / board.Width);
    }
}
