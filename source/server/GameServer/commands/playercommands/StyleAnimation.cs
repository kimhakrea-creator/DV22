using DOL.GS.PacketHandler;

namespace DOL.GS.Commands
{
    /// <summary>
    /// Plays a style's motion on your character against your target, without attacking, to pick an animation number.
    /// </summary>
    [CmdAttribute("&styleanim", ePrivLevel.Player, "Previews a style animation number on your target (no attack)", "/styleanim <number>")]
    public class StyleAnimationCommandHandler : AbstractCommandHandler, ICommandHandler
    {
        public void OnCommand(GameClient client, string[] args)
        {
            GamePlayer player = client.Player;

            if (player == null || args.Length < 2 || !ushort.TryParse(args[1], out ushort number))
            {
                DisplaySyntax(client);
                return;
            }

            if (player.TargetObject is not GameLiving target)
            {
                DisplayMessage(client, "Select a target first.");
                return;
            }

            if (IsSpammingCommand(player, "styleanim", 500))
                return;

            // Result 11 is a style hit.
            player.Out.SendCombatAnimation(player, target, (ushort) (player.ActiveWeapon?.Model ?? 0), 0, number, 0, 11, target.HealthPercent);
            DisplayMessage(client, $"Style animation {number}.");
        }
    }
}
