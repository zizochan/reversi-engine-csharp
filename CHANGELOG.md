# Changelog

## [1.1.0] - 2026-12-02

- 特殊ルール `ReversiRuleOptions` を追加しました。`ReversiRules` のメソッド（`GetNextPlayer()` / `IsEliminated()` / `ApplyGravity()` 以外）と
  `ReversiCpuSearcher` の最後の引数に渡せます（省略時は従来どおり）。
- 接地ルール（`ReversiRuleOptions.MustGround`）を追加しました。真下のマスが盤外・壁・石のいずれかのマスにしか置けません。
- 消滅ルール（`ReversiRuleOptions.BanishMode`）と、消し方を表す `ReversiBanishMode` を追加しました。挟んだ石が裏返らずに消えます。
  消し方は、全て（`All`）、方向ごとに置いた石の隣の 1 個だけ（`Adjacent`）、方向ごとにランダムな 1 個だけ（`Random`）から選べます。
  置くと消えるマスを返す `ReversiRules.GetBanishPositions()` を追加しました。
- 落下ルール（`ReversiRuleOptions.GravityFall`）を追加しました。石を置いて裏返した後に、真下が空きマスの石が落ちます。
  落ちた石を返す `ReversiRules.PlaceStone(..., out flipPositions, out falls, options)` と `ReversiRules.ApplyGravity()`、
  結果の型 `ReversiStoneFall` を追加しました。
- 少ない方が勝ちルール（`ReversiRuleOptions.LessWin`）を追加しました。終局時に石の少ないプレイヤーほど上の順位になります。
  `ReversiRules.GetPlayerResults()` の最後の引数に `ReversiRuleOptions` を渡せるようにしました。
- ループ盤ルール（`ReversiRuleOptions.LoopBoard`）を追加しました。盤面の上下・左右の端がつながり、端を越えて挟めます。
- 連鎖ルール（`ReversiRuleOptions.RensaFlip`）を追加しました。裏返った石からも挟んで裏返し、裏返る石がなくなるまで繰り返します。
  何段目の連鎖で裏返ったかを返す `ReversiRules.PlaceStone(..., out flipPositions, out flipChainSteps, out falls, options)` を追加しました。
- 手番の数の上限（`ReversiTurnOrder` の `endTurnNumber` / `EndTurnNumber` / `IsEnded()`）を追加しました。
  上限の手番が来たら、`ReversiRules.FindNextTurn()` は終局を返し、CPU もそこで終局するものとして先読みします
  （上限に達した手番で探索した場合、CPU は空の結果を返します）。
- 脱落したか（盤面に自分の石が1つもないか）を返す `ReversiRules.IsEliminated()` を追加しました。
  石が0個のプレイヤーは二度と打てないため、3人以上の対局でパスの表示や待ち時間を省く時などに使えます。

## [1.0.0] - 2026-11-17

- 初回リリース。盤面・ルール・CPU思考を提供する、汎用的なリバーシの C# ライブラリを公開しました。
