 <p align="center">
  <a href="https://godotengine.org/download/windows/">
	<img alt="Godot 4.6+" src="https://img.shields.io/badge/Godot-4.6%2B-blue">
  </a>
  <a href="LICENSE">
	<img alt="GitHub License" src="https://img.shields.io/github/license/Broken-Codes-Studio/Tactopus">
  </a>
  <img alt="Version" src="https://img.shields.io/badge/version-0.3.1-orange">
</p>

# 🐙 What is it?

**Tactopus** is a modular Godot 4 C# add-on that provides two building blocks for tactical AI systems: **token allocation** and **tactical positioning**.

It doesn't implement AI or dictate how agents behave. Instead, it provides the tools for your AI to make better tactical decisions, whether you're building a behavior tree, a state machine, or your own AI architecture.

The two systems work independently and can be integrated into both 2D and 3D projects.

## ✨ Features

### 🎟️ Token Allocation

A resource-driven system for controlling how many agents can perform actions simultaneously.

Tokens represent limited action opportunities, allowing you to control combat flow and prevent every agent from attacking at once. This is particularly useful for coordinating enemy attacks, similar to the combat pacing system used in games like DOOM.

- **Controlled aggression:** Limit how many agents can attack simultaneously.
- **Modular allocation:** Configure independent pools for different action types.
- **Dynamic allocation:** Agents acquire and release tokens as actions begin and end, with automatic expiration to prevent tokens from remaining locked indefinitely.

### 📍 Tactical Positioning

A resource-backed positioning system that helps agents find suitable positions based on their roles, requirements, and the current tactical situation.

Instead of hardcoding positions into individual agents, define tactical areas and points as reusable resources.

- **2D and 3D support:** Designed for both 2D and 3D environments.
- **Role-based positioning:** Find positions suitable for an agent's tactical role.
- **Requirement-based queries:** Filter positions based on their properties and the agent's needs.
- **Weighted scoring:** Evaluate candidate positions to find the most suitable one.
- **Occupancy management:** Track claimed positions to prevent agents from unnecessarily competing for the same spot.
- **Reusable resources:** Configure tactical areas and points independently of your AI implementation.

## 🧩 AI Integration

Tactopus is not an AI framework. It doesn't provide behavior trees, decision-making logic, or agent controllers.

Instead, it exposes systems that your AI can use:

| System | Responsibility |
| --- | --- |
| **Token Allocation** | Controls how many agents can perform actions simultaneously. |
| **Tactical Positioning** | Helps agents find and claim suitable positions. |
| **Your AI** | Decides when to request tokens, where to move, and what actions to perform. |

You can integrate Tactopus into your existing AI architecture without replacing your current systems.

## 🚧 Development Status

<badge color="warning">Early Development · v0.3.1</badge>

Tactopus is functional and actively developed. Its core systems and editor integration are implemented, with further improvements planned.

| Feature | Status |
| --- | --- |
| Token Allocation | Implemented |
| Tactical Positioning (2D) | Implemented |
| Tactical Positioning (3D) | Implemented |
| Resource-based configuration | Implemented |
| Viewport visualization and editing | Implemented |
| Node registration | Implemented |
| Resource registration | Implemented |
| Node and resource icons | Implemented |
| Editor tool button icons | Planned |
| Editor quality-of-life improvements | Planned |
| Tactical query improvements | Planned |
| Batch and asynchronous parallel processing | Planned |
| CPU-specific optimizations (SSE / AVX2) | Planned |

> ℹ️ **Note:** Due to Godot 4.x .NET limitations, Tactopus uses `addCustomType()` to register custom nodes and `[GlobalClass]` attributes to expose custom resources. These registration mechanisms are handled separately.

### 🔭 What's Next?

Future development focuses on improving editor usability, query flexibility, and runtime performance.

- **Editor improvements:** Add icons to editor tool buttons and introduce quality-of-life features.
- **Smarter tactical queries:** Improve query capabilities, filtering, and candidate evaluation.
- **Parallel processing:** Introduce batch operations and asynchronous parallel processing where appropriate.
- **CPU optimizations:** Optimize performance based on processor capabilities, including different instruction set implementations such as SSE and AVX2.

## 💾 Installation

### GitHub Submodule (Recommended)

Add the repository as a submodule:

```bash
git submodule add https://github.com/Broken-Codes-Studio/Tactopus.git addons/Tactopus
git submodule update --init --recursive
```

### GitHub Download

1. Download the latest [main branch](https://github.com/Broken-Codes-Studio/Tactopus/archive/refs/heads/main.zip).
2. Extract the archive.
3. Copy the `Tactopus` folder into your project's `addons` directory.
4. Build your Godot .NET project.

## 🙏 Credits

- [Godot Engine](https://godotengine.org/) and its contributors.
