using Logger = CardWars.Core.Logging.Logger;
using System;
using System.Collections.Generic;
using System.Linq;
using CardWars.Client.scripts.core;
using CardWars.Client.scripts.core.ui;
using CardWars.Core.Registry;
using Godot;

namespace CardWars.Client.scenes.core.ui;

public partial class ClientUiHost : CanvasLayer
{
	private readonly List<OverlayEntry> _overlays = [];
	private readonly Dictionary<ClientOverlayLayer, Control> _layers = [];
	private ClientRegistry? _registry;
	private Logger? _logger;

	public void Initialize(ClientRegistry registry, Logger logger)
	{
		if (_registry is not null)
			throw new InvalidOperationException("UI host has already been initialized.");

		_registry = registry;
		_logger = logger;
		Layer = 100;

		_layers[ClientOverlayLayer.Hud] = GetNodeOrNull<Control>("HudLayer")
			?? throw new InvalidOperationException("UI host is missing the HudLayer node.");
		_layers[ClientOverlayLayer.Modal] = GetNodeOrNull<Control>("ModalLayer")
			?? throw new InvalidOperationException("UI host is missing the ModalLayer node.");
		_layers[ClientOverlayLayer.Toast] = GetNodeOrNull<Control>("ToastLayer")
			?? throw new InvalidOperationException("UI host is missing the ToastLayer node.");

		_layers[ClientOverlayLayer.Hud].MouseFilter = Control.MouseFilterEnum.Ignore;
		_layers[ClientOverlayLayer.Modal].MouseFilter = Control.MouseFilterEnum.Ignore;
		_layers[ClientOverlayLayer.Toast].MouseFilter = Control.MouseFilterEnum.Ignore;
	}

	public Control? Open(ClientOverlayRequest request, IClientOverlayOwner owner)
	{
		if (_registry is null || _logger is null)
			throw new InvalidOperationException("UI host has not been initialized.");

		var node = _registry.UserInterface.Instantiate<Control>(request.OverlayId);
		if (node is null)
		{
			_logger.Error($"Could not instantiate overlay [{request.OverlayId}]");
			return null;
		}

		var layerId = request.Options.PassThroughInput
			? ClientOverlayLayer.Hud
			: request.Options.Layer;
		var layer = _layers[layerId];
		
		var entry = new OverlayEntry(node, owner, request.Options);
		_overlays.Add(entry);

		layer.AddChild(node);
		node.Visible = true;

		if (node is IClientOverlayController controller)
		{
			entry.Controller = controller;
			controller.Open(new ClientOverlayContext(this, owner, request.Payload, _registry, _logger));
		}

		UpdateLayerInput();
		return node;
	}

	public void Close(Control node)
	{
		var entry = _overlays.FirstOrDefault(entry => ReferenceEquals(entry.Node, node));
		if (entry is null) return;

		_overlays.Remove(entry);
		entry.Controller?.Close();
		entry.Node.QueueFree();
		UpdateLayerInput();
	}

	public void CloseOwnedBy(IClientOverlayOwner owner)
	{
		foreach (var entry in _overlays.Where(entry => ReferenceEquals(entry.Owner, owner)).ToList())
			Close(entry.Node);
	}

	public void CloseAll()
	{
		foreach (var entry in _overlays.ToList())
			Close(entry.Node);
	}

	private void UpdateLayerInput()
		=> _layers[ClientOverlayLayer.Modal].MouseFilter = _overlays.Any(entry => entry.Options.Modal)
			? Control.MouseFilterEnum.Stop
			: Control.MouseFilterEnum.Ignore;

	private sealed class OverlayEntry(Control node, IClientOverlayOwner owner, ClientOverlayOptions options)
	{
		public Control Node { get; } = node;
		public IClientOverlayOwner Owner { get; } = owner;
		public ClientOverlayOptions Options { get; } = options;
		public IClientOverlayController? Controller { get; set; }
	}
}
