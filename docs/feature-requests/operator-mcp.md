# Ride Operator MCP Server

I want an MCP server that lets an AI agent operate the BoogaBooster ride the way a human
operator does from the dashboard. For example: *"Run three ride cycles, keep the queue
moving, and stop safely if it starts raining."*

The server must be written in **C#** and created from the **.NET MCP Server project
template** (`dotnet new mcpserver`). It belongs to the `Controller` module.

## What the agent can see

- Ride status: lifecycle state, rotation speeds, motor power and direction, brake,
  occupied seats, load balance and G-forces.
- Which state changes are allowed right now, and why the others are blocked.
- Queue length and the current weather.

## What the agent can do

The same as the dashboard controls: open loading, declare the ride safe, start, stop,
emergency stop, set motor power and direction for the mill and hubs, and work the engine
brake. Each action says whether it was accepted, and if not, why.

## Safety

- The ride's existing rules always apply. The server adds no shortcuts or overrides.
- A person confirms before the ride starts. This can be turned off for demos.
- Emergency stop is always available at once, without confirmation.
- The agent can't change the weather, the queue or the physics.

## Out of scope

Boarding passengers by hand, ride history, and authentication (local and demo use only).
