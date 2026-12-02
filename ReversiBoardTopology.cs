namespace Zizo.Reversi
{
    // 盤の形から計算する、マスのつながり（各マスの8方向の隣のマス）
    // ルールの判定に必要な情報だけを持ち、CPUの設定には依存しない
    // 作るのに盤の大きさ分の計算がかかるため、ReversiBoard.GetTopology() で壁の配置が変わるまで使い回す
    internal class ReversiBoardTopology
    {
        public const int DirectionCount = 8;
        public const int NoNeighbor = -1;

        // 方向nと方向n+4は逆向き
        private static readonly int[] DirectionX = { 1, 1, 0, -1, -1, -1, 0, 1 };
        private static readonly int[] DirectionY = { 0, 1, 1, 1, 0, -1, -1, -1 };

        // [マス * 8 + 方向] → 隣のマス。盤外・壁の場合は NoNeighbor
        private readonly int[] _neighbors;

        // [マス] → 真下のマス。盤外・壁の場合は NoNeighbor
        // ループ盤でも一番下の行は地面のままにするため、上下の端をつなげない
        private readonly int[] _belowCells;

        // loopBoard: ループ盤か。ループ盤の時は、盤面の端のマスの隣を、反対側の端のマスにする（上下・左右・斜めとも）
        public ReversiBoardTopology(int width, int height, int[] cells, bool loopBoard)
        {
            _neighbors = BuildNeighbors(width, height, cells, loopBoard);
            _belowCells = BuildBelowCells(width, cells);
        }

        public int GetNeighbor(int cell, int direction) =>
            _neighbors[cell * DirectionCount + direction];

        // 真下のマス（接地・落下の判定用）。ループ盤でも、一番下の行の下は盤外になる
        public int GetBelow(int cell) => _belowCells[cell];

        // 真下のマスは、ループ盤かどうかによらず、一番下の行の下を盤外とする
        private static int[] BuildBelowCells(int width, int[] cells)
        {
            var belowCells = new int[cells.Length];
            for (int cell = 0; cell < cells.Length; cell++)
            {
                int below = cell + width;
                bool isInside = below < cells.Length;
                belowCells[cell] =
                    isInside && cells[below] != ReversiBoard.Wall ? below : NoNeighbor;
            }
            return belowCells;
        }

        private static int[] BuildNeighbors(int width, int height, int[] cells, bool loopBoard)
        {
            var neighbors = new int[cells.Length * DirectionCount];
            for (int cell = 0; cell < cells.Length; cell++)
            {
                int x = cell % width;
                int y = cell / width;
                for (int direction = 0; direction < DirectionCount; direction++)
                {
                    int neighborX = x + DirectionX[direction];
                    int neighborY = y + DirectionY[direction];
                    if (loopBoard)
                    {
                        neighborX = (neighborX + width) % width;
                        neighborY = (neighborY + height) % height;
                    }
                    bool isInside =
                        neighborX >= 0 && neighborX < width && neighborY >= 0 && neighborY < height;
                    int neighbor = neighborY * width + neighborX;
                    neighbors[cell * DirectionCount + direction] =
                        isInside && cells[neighbor] != ReversiBoard.Wall ? neighbor : NoNeighbor;
                }
            }
            return neighbors;
        }
    }
}
