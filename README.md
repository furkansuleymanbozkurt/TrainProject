# Rail Town

An isometric train trading game set in the steppe. Connect towns with rails, buy where goods are made, sell where they are wanted, grow the train and reach the money goal. Unity 6000.3.5f1, URP.

![Menu](Docs/Screenshots/menu.jpg)
![Station](Docs/Screenshots/station.jpg)
![Bridge](Docs/Screenshots/bridge.jpg)

## Running

1. Open the project with Unity 6000.3.5f1.
2. Choose **Rail Town > Open and Play** in the top menu, or open `Assets/Scenes/RailTown.unity` and press Play.
3. For a Windows build choose **Rail Town > Build Windows Player** (output: `Builds/Windows`).

`Assets/Scenes/Game.unity` is the test scene from the first week. It is not part of the game.

## How to play

The loop: **station → journey → market → upgrade**. The first level teaches it step by step.

| Key | Action |
| --- | --- |
| W / S | Speed up / brake and reverse |
| 1, drag with the left button | Lay rails (switches, curves and bridges are made for you) |
| 2 | Remove rails |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Right drag, mouse wheel | Move the camera, zoom |
| Click a town sign | Choose the next stop (switches are set for you) |
| T / F / H | Turn the train / follow it / whistle |
| Esc | Put the tool down, pause |

On a town sign a green circle is what the town makes, an orange circle is what it wants.

- **Win:** all towns are connected and the money goal is reached. 1 to 3 stars, by time.
- **Lose:** no money, no cargo and no passengers.
- **Levels:** five levels and a free mode. An unfinished run continues from the menu.

## Code structure

| Assembly | Contents |
| --- | --- |
| `Game.Collections` | Our own data structures |
| `Game.Simulation` | Pure C# game core, no UnityEngine reference |
| `Game.Runtime` | Graphics, input, UI and sound |
| `Game.Editor` | Scene builder and build menu |
| `Tests` | EditMode tests |

| Structure | Used for | Cost |
| --- | --- | --- |
| `ArrayStack` | Undo / redo of rails | Push, Pop: amortized O(1) |
| `RingQueue` | Passengers waiting on the platform | Enqueue, Dequeue: amortized O(1) |
| `DoublyLinkedList` | The wagons | Add, remove: O(1); reverse: O(n) |
| `MinHeap` | Route finding (Dijkstra) | Push, Pop: O(log n) |
| `MergeSort` | Market list | O(n log n), stable |

The gameplay code does not use the built-in `Stack`, `Queue`, `LinkedList`, `PriorityQueue`, `Sort` or `OrderBy`. `BannedApiTests` checks this.

## Tests

**Window > General > Test Runner > EditMode > Run All**. One of the tests is a bot that plays all five levels from start to end and shows that each can be won.

The maps are text in `LevelCatalog.cs` and can be edited in `Resources/Levels.asset`.

## License

The fonts Alfa Slab One and Fira Sans are distributed under the SIL Open Font License (`Assets/Main/Game/Fonts`). Design document: `Docs/GDD.pdf` (Turkish original: `Assets/GDD.pdf`).
