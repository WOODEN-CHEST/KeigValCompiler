namespace KeigValCompiler.Semantician.Library.Bindings;

/* KGVL.Server.MinecraftServer: the one server, and what it does as an audience, sending to every player online. */
internal class ServerBindings : ILibraryBindingProvider
{
    // Static fields.
    private const string NAME_INSTANCE = "Instance";
    private const string NAME_SEND_MESSAGE = "SendMessage";
    private const string NAME_SEND_ACTION_BAR = "SendActionBar";


    // Inherited methods.
    public void AddBindings(LibraryBindingTable table)
    {
        ArgumentNullException.ThrowIfNull(table, nameof(table));
        SignatureBuilder Server = new(LibraryTypes.MinecraftServer);

        table.AddIntrinsic(Server.StaticPropertyGetter(NAME_INSTANCE, Server.Self),
            IntrinsicOperation.ServerInstance);
        table.AddIntrinsic(Server.StaticMethod(NAME_SEND_MESSAGE, null, LibraryTypes.TextComponent),
            IntrinsicOperation.SendMessage);
        table.AddIntrinsic(Server.StaticMethod(NAME_SEND_ACTION_BAR, null, LibraryTypes.TextComponent),
            IntrinsicOperation.SendActionBar);
    }
}
