# ByteLap

Watch a grid of 60 race cars teach themselves to drive, then grab the wheel and try to beat them.

Each car has a tiny neural network (7 distance sensors + speed → 12 hidden → steer and gas). Cars that crash or stall drop out; when a generation ends, the best breed the next one (elitism, crossover, mutation). The leader's brain is drawn live while it drives.

Built with C# and Godot 4.8 .NET.

## Play

```bash
godot-mono --path . --import      # first time only
godot-mono --path .
```

| Key | Action |
|---|---|
| F | Drive yourself (WASD / arrows / gamepad), Esc to stop |
| C | Follow camera / overview |
| 1 2 3 | Sim speed 1x / 4x / 16x |
| Space | Pause |

Three tracks: Sunset Loop, Hairpin Pass, Switchback. The best brain carries over when you switch tracks, so you can watch it generalise (or not). Progress and lap records save to `user://bytelap.json`.

## Test

```bash
godot-mono --headless --path . -- --selftest
```

Checks the tracks don't overlap, the brain's outputs and that a population actually learns over 30 generations. Exit code = number of failures.
