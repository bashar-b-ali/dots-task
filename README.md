# Unity DOTS High-Performance Swarm Simulation

A high-performance swarm simulation built using Unity's Data-Oriented Technology Stack (DOTS), demonstrating ECS architecture, Burst compilation, and parallel job processing for managing massive numbers of entities at 60+ FPS.

## Features

- **High Performance**: Handles 10,000+ entities at stable 60 FPS using DOTS
- **Burst-Compiled Movement**: All entity movement runs through Burst-compiled IJobEntity jobs
- **Random Wandering AI**: Each entity picks random targets within bounds and moves toward them
- **Free Camera Controller**: WASD movement, mouse look, scroll zoom for exploring the swarm
- **Real-time Stats**: FPS counter, entity count, frame time display
- **Modular Architecture**: Clean separation via Assembly Definitions

## Architecture

### Assembly Definitions

The project follows the required three-assembly structure:

| Assembly | Contents | Dependencies |
|----------|----------|--------------|
| `Atherion.Core.Runtime` | Component data structs (MovementData, RandomMovementData, etc.) | Unity DOTS packages only |
| `Atherion.Swarm.Authoring` | MonoBehaviours, Bakers, ScriptableObjects | Core.Runtime |
| `Atherion.Swarm.Systems` | ECS Systems (RandomMovementSystem, SpawnerSystem) | Core.Runtime only (NOT Authoring) |

### Components

- **MovementData**: Stores entity movement speed
- **RandomMovementData**: Contains target position, bounds, and per-entity random generator
- **SwarmEntityTag**: Zero-size tag for efficient querying
- **SpawnRequest**: Triggers batch entity spawning

### Systems

- **SpawnerSystem**: Runs once at startup, batch-instantiates entities from prefab
- **RandomMovementSystem**: Burst-compiled parallel job that moves all entities toward random targets

## Performance Optimizations

1. **Burst Compilation**: All movement logic uses `[BurstCompile]` for native performance
2. **IJobEntity Pattern**: Efficient parallel iteration over entity archetypes
3. **Batch Instantiation**: Uses `EntityManager.Instantiate(prefab, entities)` for optimal spawning
4. **Frame-Rate Independence**: All movement uses `SystemAPI.Time.DeltaTime`
5. **Data-Only Components**: Pure struct components without managed references
6. **Per-Entity Random Generators**: Avoids contention with individual `Unity.Mathematics.Random` per entity

## Setup Instructions

### 1. Open in Unity

Open this project in Unity 6 (6000.0.x) or later with the Entities package.

### 2. Create Entity Prefab

1. Create a new GameObject in a SubScene
2. Add a mesh (cube, sphere, or import a Mixamo character)
3. Add the `SwarmEntityAuthoring` component
4. Convert to prefab

### 3. Create SwarmSettings Asset

1. Right-click in Project window
2. Select **Create > Atherion > Swarm Settings**
3. Configure parameters:
   - **Entity Count**: Start with 10,000
   - **Movement Speed**: 5-10 units/second
   - **Spawn Area Size**: 100 units
   - **Entity Prefab**: Assign your prefab

### 4. Setup Scene

Use the editor helper: **Atherion > Setup Swarm Scene**

Or manually:
1. Create a ground plane
2. Add `SwarmSpawnerAuthoring` to an empty GameObject
3. Assign your SwarmSettings asset
4. Add `FreeCameraController` to Main Camera
5. Add `PerformanceStatsUI` to Main Camera

### 5. Run

Enter Play Mode. Entities will spawn and begin wandering randomly.

## Controls

| Input | Action |
|-------|--------|
| WASD | Move camera |
| Mouse Right | Look around |
| Scroll Wheel | Zoom in/out |
| Shift | Sprint (faster movement) |
| Q/E or Ctrl/Space | Move down/up |

## Scaling Guidelines

Target entity counts at 60 FPS (approximate, varies by hardware):

| Hardware Tier | Simple Mesh | Animated Character |
|--------------|-------------|-------------------|
| Mid-range | 50,000+ | 5,000-10,000 |
| High-end | 100,000+ | 15,000-25,000 |

For maximum density:
- Use simple meshes (cubes) without animations
- Disable shadows on entities
- Use GPU instancing materials
- Keep spawn area reasonable to manage draw calls

## Requirements

- Unity 6 (6000.0.x) or later
- Entities 1.3.x
- Entities Graphics 1.3.x
- Burst 1.8.x
- Collections 2.4.x

## Project Structure

```
Assets/
├── Scripts/
│   ├── Atherion.Core.Runtime/     # Component definitions
│   ├── Atherion.Swarm.Authoring/  # Bakers, MonoBehaviours, SOs
│   ├── Atherion.Swarm.Systems/    # ECS Systems
│   ├── Camera/                    # Free camera controller
│   ├── UI/                        # Performance stats display
│   └── Editor/                    # Scene setup utilities
├── Prefabs/                       # Entity prefabs
├── ScriptableObjects/             # SwarmSettings assets
└── Scenes/                        # Sample scenes
```

## Animation Support

For animated entities (Mixamo characters):
1. Import FBX with animation
2. Set Animation Type to "Generic" or "Humanoid"
3. The hybrid renderer will handle animation playback
4. Note: Skeletal animation significantly impacts performance; reduce entity count accordingly

## License

This project is provided as a technical demonstration.
