using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace ExactCooldowns;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/ecd";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!;

    private readonly Configuration config;
    private readonly WindowSystem windowSystem = new("ExactCooldowns");
    private readonly ConfigWindow configWindow;
    private readonly NativeCooldownModifier cooldownModifier;

    public Plugin()
    {
        config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        configWindow = new ConfigWindow(config);
        windowSystem.AddWindow(configWindow);

        cooldownModifier = new NativeCooldownModifier(config);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Opens Exact Cooldowns settings."
        });

        PluginInterface.UiBuilder.Draw += windowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleConfigUi;
    }

    private void OnCommand(string command, string args) => ToggleConfigUi();

    private void ToggleConfigUi() => configWindow.IsOpen = !configWindow.IsOpen;

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi;
        CommandManager.RemoveHandler(CommandName);
        cooldownModifier.Dispose();
        windowSystem.RemoveAllWindows();
    }
}