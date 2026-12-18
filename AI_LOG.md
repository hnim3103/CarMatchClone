# AI log

The full task-by-task log is in this file's git history.

| Task | Tool | What the AI did | What I had to fix |
|---|---|---|---|
| Choosing a game, docs and plan | Claude | Compared the 3 games, suggested Car Match, wrote the docs from my decisions | It counted booster uses per level; I changed that to the whole game |
| Core rules | Claude | Wrote the level checks, road search, board and game state, and failing tray tests; I wrote the tray rules | Its `CarTaken?.Invoke(car, Tray.Add(car))` skipped `Tray.Add` when nothing listened; the tests caught it |
| Garages | Claude | Wrote the garage queue and its tests; I wrote the `PlaceCar` check | My `PlaceCar` called itself forever; Claude caught it in review |
| Boosters and progress | Claude | Wrote Undo, Shuffle, + Slot, Magnet, saved uses and rewards | It allowed undo for cars from the waiting row, which wastes a use; I pointed it out |
| Difficulty measure | Claude + Codex | Claude proposed D; Codex wrote the simulated players and level acceptance | It first set difficulty by estimate; I asked for a formula. Claude's review caught a simulated player peeking at the next garage car |
| Levels, colours, generator and level tool | Codex + Claude | Built the generator, replay variants, palette checks and the Editor window | It made levels with up to 10 colours; I limited each level to 5 |
| Playable view | Codex + Claude | Built the board, car motion, HUD and menu | Cars drove straight through the grid, the result panel covered the last merge, and the HUD buttons did nothing; I found all three by playing |
| Art | Codex | Scripted the toy car with 5 expressions, then the roads, tray, garages and HUD art | It drew the background as a gradient; I had asked for paving |
| Sound | Claude | Wrote the sound plan and player, generated sounds with ElevenLabs | The generated sounds were poor; I had them replaced with Kenney CC0 sounds |
| Fast taps during a merge | Claude + Codex | Wrote a stress test that taps through every level, then fixed overlaps and stuck cars | The first fix made cars stop and wait; I described how they should keep moving and turn |
| Tap order and game speed | Claude + Codex | Both analysed the same evidence and debated; Codex's version was kept | I spotted the empty reserved slots and asked for tap order, then found the cars too fast and named the cause |
| Web build | Claude | Played the build in a scripted browser, found that no cars appeared because the paint came from an Editor-only material, fixed it and wrote a page that fits any window | I ran the Unity builds; the fix needed no change from me |
| Level design review | Claude + Codex | Each wrote its own rules to check the solver and all 45 boards, then debated; Claude added two warnings to the level tool | I asked how we know a level has more than one way to win and no easy colour groups; the checks did not cover either |
