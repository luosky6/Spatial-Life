[简体中文](README.md) | English

# SpatialLife

**Open-source Spatial Agent Runtime for Persistent Digital Life**

Bring a digital character into your real room: in Meta Quest 3 mixed reality she sees and remembers your space, talks and interacts with you, and keeps living in a digital room on your PC after you take the headset off. Local-first, no self-hosted cloud, PC optional.

> **Status: M0 technical validation.** The repository currently holds the specification and the engineering skeleton only; nothing is usable yet. Roadmap: [spec §20.1](docs/PROJECT_SPEC.md) (Chinese).

## Planned capabilities

- Standalone Quest 3: a VRM humanoid character in MR, Chinese voice conversation with barge-in
- Object detection, 3D localisation and persistent spatial memory ("where is my cup?")
- Real / virtual dual world: the character arranges virtual items only, restored at the same real-world spot across sessions
- Persistent life state with offline compensation; PC digital room (M2); DSH plugin (M4)
- Character packs: swappable model, persona and voice

## Repository layout

| Path | Contents |
|---|---|
| [`core/`](core/) | Engine-agnostic C# core shared by Quest and PC (no Unity dependency) |
| [`unity/`](unity/) | Unity project: presentation and device layers |
| [`schema/`](schema/) | JSON Schemas: cross-language contracts |
| [`config/`](config/) | Layered configuration: defaults, profiles, local overrides |
| [`content/`](content/) | Shipped content (default character pack) |
| [`bridge-dsh/`](bridge-dsh/) · [`sidecar/`](sidecar/) · [`tools/`](tools/) | DSH plugin · optional PC services · capture/replay and analysis tools |
| [`docs/`](docs/README.md) | Spec, architecture, conventions, validation plan (Chinese first) |

## Development

Requires git, Python ≥ 3.11 with [uv](https://docs.astral.sh/uv/), .NET SDK 10 and git-lfs; Unity 6 LTS with the Meta XR SDK from SP00 onwards.

```bash
make setup
```

```bash
make verify
```

Collaboration rules for humans and coding agents: [AGENTS.md](AGENTS.md) and [CONTRIBUTING.md](CONTRIBUTING.md).

## Licence

Code is licensed under [Apache-2.0](LICENSE). Character models, voices and other assets are licensed separately; see [THIRD_PARTY.md](THIRD_PARTY.md). This project is not affiliated with DeepSeek or Meta, and the repository contains no third-party character likeness.
