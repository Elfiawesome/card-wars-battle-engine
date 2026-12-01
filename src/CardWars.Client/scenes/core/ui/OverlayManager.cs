using Logger = CardWars.Core.Logging.Logger;
using System;
using System.Collections.Generic;
using System.Linq;
using CardWars.Client.scenes.core.game_session;
using CardWars.Client.scripts.core;
using CardWars.Client.scripts.core.ui;
using CardWars.Core.Data.Tags;
using CardWars.Core.Logging;
using Godot;

namespace CardWars.Client.scenes.core.ui;

// Session-wide overlay host. Owns all overlay layers and tracked views.
public partial class OverlayManager : CanvasLayer
{
	// Layer containers indexed by scope and kind.
	private readonly Dictionary<(OverlayScope Scope, OverlayKind Kind), Control> _layers = [];
	private readonly List<OverlayEntry> _entries = [];
	private ClientRegistry? _registry;
	private Logger? _logger;
	private ClientInstance? _instance;

	// Binds the manager once after the client registry is loaded.
	public void Initialize(ClientRegistry registry, Logger logger)
	{
		if (_registry is not null)
			throw new InvalidOperationException("Overlay manager has already been initialized.");

		_registry = registry;
		_logger = logger;

		// Resolve the scope/kind containers authored in the overlay scene.
		_layers[(OverlayScope.Instance, OverlayKind.Hud)] = GetLayer("InstanceScope/Hud");
		_layers[(OverlayScope.Instance, OverlayKind.Modal)] = GetLayer("InstanceScope/Modal");
		_layers[(OverlayScope.Instance, OverlayKind.Toast)] = GetLayer("InstanceScope/Toast");
		_layers[(OverlayScope.Global, OverlayKind.Hud)] = GetLayer("GlobalScope/Hud");
		_layers[(OverlayScope.Global, OverlayKind.Modal)] = GetLayer("GlobalScope/Modal");
		_layers[(OverlayScope.Global, OverlayKind.Toast)] = GetLayer("GlobalScope/Toast");

		// Containers stay input-transparent; each overlay root owns input behavior.
		GetLayer("InstanceScope").MouseFilter = Control.MouseFilterEnum.Ignore;
		GetLayer("GlobalScope").MouseFilter = Control.MouseFilterEnum.Ignore;

		foreach (var layer in _layers.Values)
			layer.MouseFilter = Control.MouseFilterEnum.Ignore;
	}

	// Instance overlays are closed whenever the active instance changes.
	public void SetInstance(ClientInstance? instance)
	{
		if (ReferenceEquals(_instance, instance)) return;

		CloseScope(OverlayScope.Instance);
		_instance = instance;
	}

	// UI entry point. The generic overload returns the concrete overlay type.
	public Control? Open(OverlayRequest request) => Open<Control>(request);

	public TView? Open<TView>(OverlayRequest request)
		where TView : Control
	{
		if (_registry is null || _logger is null)
			throw new InvalidOperationException("Overlay manager has not been initialized.");

		if (request.Scope == OverlayScope.Instance && _instance is null) { _logger.Warn($"Cannot open instance overlay [{request.SceneId}] without an active instance."); return null; }
		if (_instance is not { } instance) return null;

		// Create View Node
		var view = _registry.UserInterface.Instantiate<Control>(request.SceneId);
		if (view is null)
		{
			_logger.Error($"Could not instantiate overlay [{request.SceneId}]");
			return null;
		}
		view.Visible = true;

		// Add entry
		var entry = new OverlayEntry(view, request);
		_entries.Add(entry);

		// Add the view node to the parent/layer
		var parent = request.Parent ?? _layers[(request.Scope, request.Kind)];
		parent.AddChild(view);

		entry.Parent = _entries.FirstOrDefault(candidate => ReferenceEquals(candidate.View, request.Parent));
		entry.Parent?.Children.Add(entry);

		var context = new OverlayContext(this, view, instance, request);
		entry.Controller = view as IOverlayController;
		entry.Controller?.Open(context);

		return _entries.Contains(entry) && !entry.IsClosing ? view as TView : null;
	}

	// Public close path; animated controllers report completion through the callback.
	public void Close(Control view)
	{
		var entry = _entries.FirstOrDefault(candidate => ReferenceEquals(candidate.View, view));
		if (entry is not null) CloseEntry(entry);
	}

	// Teardown paths are immediate because the instance/session is going away.
	public void CloseScope(OverlayScope scope)
	{
		foreach (var entry in _entries.Where(candidate => candidate.Request.Scope == scope).ToList())
			CloseImmediate(entry);
	}

	public void CloseAll()
	{
		foreach (var entry in _entries.ToList())
			CloseImmediate(entry);
	}

	// Waits for child overlays and the controller before freeing this view.
	private void CloseEntry(OverlayEntry entry, Action? onClosed = null)
	{
		if (entry.IsClosing)
		{
			onClosed?.Invoke();
			return;
		}

		entry.IsClosing = true;

		var pending = entry.Children.Count + 1;
		void Complete()
		{
			pending--;
			if (pending > 0) return;

			RemoveEntry(entry);
			onClosed?.Invoke();
		}

		foreach (var child in entry.Children.ToList())
			CloseEntry(child, Complete);

		if (entry.Controller is { } controller) controller.Close(Complete);
		else Complete();
	}

	// Skips exit animations during instance/session teardown.
	private void CloseImmediate(OverlayEntry entry)
	{
		if (entry.IsClosing)
		{
			RemoveEntry(entry);
			return;
		}

		entry.IsClosing = true;

		foreach (var child in entry.Children.ToList())
			CloseImmediate(child);

		if (entry.Controller is { } controller) controller.Close(() => { });
		RemoveEntry(entry);
	}

	// Removes tracking and frees the view.
	private void RemoveEntry(OverlayEntry entry)
	{
		_entries.Remove(entry);
		entry.Parent?.Children.Remove(entry);

		if (IsInstanceValid(entry.View))
			entry.View.QueueFree();
	}

	private Control GetLayer(string path)
		=> GetNodeOrNull<Control>(path)
			?? throw new InvalidOperationException($"Overlay manager is missing layer [{path}].");

	// Tracks one open view and its parent/child relationships.
	private sealed class OverlayEntry(Control view, OverlayRequest request)
	{
		public Control View { get; } = view;
		public OverlayRequest Request { get; } = request;
		public OverlayEntry? Parent { get; set; }
		public List<OverlayEntry> Children { get; } = [];
		public IOverlayController? Controller { get; set; }
		public bool IsClosing { get; set; }
	}
}
