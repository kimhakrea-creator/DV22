using System.Linq;
using DOL.GS.PacketHandler;

namespace DOL.GS.Commands
{
    /// <summary>
    /// Shows where each companion in the group really is, according to the server, and draws the nearby ones again.
    /// Added to find out why a companion sometimes vanishes from the screen.
    /// </summary>
    [CmdAttribute("&comps", ePrivLevel.Player, "Shows your companions' state and redraws the nearby ones", "/comps")]
    public class CompanionStatusCommandHandler : AbstractCommandHandler, ICommandHandler
    {
        public void OnCommand(GameClient client, string[] args)
        {
            GamePlayer player = client.Player;
            var companions = player?.Group?.GetMembersInTheGroup().OfType<GameBot>().ToList();

            if (companions == null || companions.Count == 0)
            {
                DisplayMessage(client, "You have no companions in your group.");
                return;
            }

            foreach (GameBot bot in companions)
            {
                string where = bot.CurrentRegionID == player.CurrentRegionID
                    ? $"distance={(int)bot.GetDistanceTo(player)}"
                    : $"other region {bot.CurrentRegionID}";
                DisplayMessage(client, $"{bot.Name}: {(bot.IsAlive ? "alive" : "DEAD")}, hp={bot.HealthPercent}%, " +
                    $"state={bot.ObjectState}, {where}, visible={player.CanDetect(bot)}, at={bot.X},{bot.Y},{bot.Z}");
                bot.RedrawFor(player);
            }
        }
    }
}
