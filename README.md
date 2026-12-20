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
| Tab / Esc | Menu |

**Menu**
- **Home:** up to 4 AIs, each with its own name, paint, brain and records.
- **Tracks:** a 6-track campaign. Bronze, silver and gold lap times; bronze on a track opens the next one. One brain drives every track.
- **AI Lab:**
  - Driving style (what the score rewards) and learning style (how much each child changes).
  - Sensors: ray count, field of view, range, plus speed, steering, track position and bends ahead.
  - Brain: direct, 1 or 2 hidden layers, neurons per layer.
  - Fine tuning: population, elites, mutation rate and strength, crossover, fresh brains, and every reward and penalty weight.
  - Sensor and brain changes restart the AI. Evolution and reward changes apply from the next generation.

Progress saves to `user://bytelap.json`. A save from the first version moves into the first AI.

Medal times come from `godot-mono --headless --path . -- --calibrate [track]`: gold = the best lap after 120 generations of the "Time attack" style, silver = gold x 1.07, bronze = gold x 1.3.

## Test

```bash
godot-mono --headless --path . -- --selftest
```

Checks that tracks don't overlap and medals are ordered, that every sensor and brain setup fits, that saves round-trip, and that a population learns over 30 generations. Exit code = number of failures.
