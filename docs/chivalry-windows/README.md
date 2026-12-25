# Chivalry 2 numbers: Windows job

**Done on Dec 24, 2026.** The answers are in [results/RESULTS.md](results/RESULTS.md). The steps below are only needed to repeat it, for example after a game update.

The Claude agent on the Windows PC reads the real numbers from the installed game. Nothing in the game is changed.

## What to do

1. **Install Chivalry 2** and let it finish updating. Do not install any mods. Then close the game.
2. **Copy this whole folder** (`chivalry-windows`) to the Windows PC, for example to `C:\chivalry-windows`. A USB stick or cloud drive is fine.
3. **Open Claude Code in that folder** and paste this:

   > Read CLAUDE.md and TASKS.md in this folder, then do the tasks in order. The game is installed. Ask me before you download or install anything.

4. **Answer its questions.** It will probably ask to install the .NET 10 SDK, a free tool from Microsoft of a few hundred MB.
5. **Copy the `results` folder back** to `docs/chivalry-windows/results` on the Mac, and tell Claude there that it is back.

The game's license was not checked. If you want to be sure that reading its files is allowed, look at that before step 3.

## What is in here

| File | For |
| --- | --- |
| `CLAUDE.md` | Rules for the Windows agent, loaded automatically |
| `TASKS.md` | The tasks, in order |
| `known/` | Numbers we already have, to compare with |
| `tool/` | A small read-only program that reads the game's files |
| `results/` | Where the answers go. `RESULTS.md` is the form to fill in |
