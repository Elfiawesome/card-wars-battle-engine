using CardWars.Client.scenes.core.ui;
using CardWars.Client.scripts.core;
using CardWars.Core.Data.Tags;
using CardWars.Core.Logging;
using CardWars.Core.Registry;

namespace CardWars.Client.scripts.core.ui;

public enum ClientOverlayLayer
{
	Hud,
	Modal,
	Toast
}

public sealed record ClientOverlayOptions(
	bool Modal = true,
	bool PassThroughInput = false,
	bool CloseOnInstanceChange = true,
	ClientOverlayLayer Layer = ClientOverlayLayer.Modal
);

public sealed record ClientOverlayRequest(
	ResourceId OverlayId,
	DataTag Payload,
	ClientOverlayOptions Options
);

public interface IClientOverlayOwner;

public sealed record ClientOverlayContext(
	ClientUiHost Host,
	IClientOverlayOwner Owner,
	DataTag Payload,
	ClientRegistry Registry,
	Logger Logger
);

public interface IClientOverlayController
{
	void Open(ClientOverlayContext context);
	void Close();
}

