using Logger = CardWars.Core.Logging.Logger;
using System;
using CardWars.BattleEngine.Input;
using CardWars.Client.scenes.core.game_session;
using CardWars.Client.scenes.core.ui;
using CardWars.Client.scripts.core;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;
using Godot;

namespace CardWars.Client.scripts.core.ui;

public enum OverlayScope
{
	// ClientInstance-bound UI
	Instance,

	// Everyting :0
	Global
}

public enum OverlayKind
{
	// Non-blocking gameplay UI
	Hud,

	// Blocks input to lower UI while open
	Modal,

	// Transient, non-interactive notification shown above other UI
	Toast
}

public interface IOverlayController
{
	void Open(OverlayContext context);
	void Close(Action onClosed);
}

public sealed record OverlayRequest(
	OverlayScope Scope,          // Lifetime: instance or global.
	OverlayKind Kind,            // Layer: hud, modal, or toast.

	ResourceId SceneId,          // Registered UI scene to instantiate.

	Control? Parent = null,      // Optional parent overlay view.
	CompoundTag? Payload = null, // Optional controller data.
	Action<IInput>? SendInput = null // Optional input callback for prompts.
);


public sealed class OverlayContext(
	OverlayManager host,
	Control view,
	ClientInstance instance,
	OverlayRequest request
)
{
	public OverlayManager Host { get; } = host;
	public Control View { get; } = view;
	public ClientInstance Instance { get; } = instance;
	public ClientRegistry Registry => Instance.Registry.Client ?? throw new InvalidOperationException("Client registry is not available.");
	public Logger Logger => Instance.Logger;

	// Shorthand
	public OverlayScope Scope => Request.Scope;
	public OverlayKind Kind => Request.Kind;
	public CompoundTag Payload => Request.Payload ?? new CompoundTag();
	public Action<IInput>? SendInput => Request.SendInput;
	public OverlayRequest Request { get; } = request;

	public TInstance? GetInstance<TInstance>() where TInstance : ClientInstance
		=> Instance as TInstance;
}