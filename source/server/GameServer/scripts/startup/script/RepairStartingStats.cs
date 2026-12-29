using System;
using System.Linq;

using DOL.Events;
using DOL.GS.PacketHandler;

namespace DOL.GS.GameEvents
{
	/// <summary>
	/// Characters created directly at a high starting level used to get no class stat gains.
	/// Adds them once, when such a character enters the game.
	/// </summary>
	public static class RepairStartingStats
	{
		// From this level the gains are larger than the 30 starting points can ever make up,
		// so a character without them cannot be confused with a normal one.
		private const int MinimumLevel = 24;

		[ScriptLoadedEvent]
		public static void OnScriptLoaded(DOLEvent e, object sender, EventArgs args)
		{
			GameEventMgr.AddHandler(GamePlayerEvent.GameEntered, new DOLEventHandler(OnGameEntered));
		}

		[ScriptUnloadedEvent]
		public static void OnScriptUnloaded(DOLEvent e, object sender, EventArgs args)
		{
			GameEventMgr.RemoveHandler(GamePlayerEvent.GameEntered, new DOLEventHandler(OnGameEntered));
		}

		private static void OnGameEntered(DOLEvent e, object sender, EventArgs args)
		{
			if (sender is not GamePlayer player || player.Level < MinimumLevel)
				return;

			ICharacterClass charClass = player.CharacterClass;

			// A base class has to be promoted first: the gains depend on the advanced class.
			if (charClass == null || charClass.PrimaryStat == eStat.UNDEFINED || !charClass.HasAdvancedFromBaseClass())
				return;

			if (!GlobalConstants.STARTING_STATS_DICT.TryGetValue((eRace)player.Race, out var raceStats))
				return;

			int primary = player.Level - 5;
			int secondary = charClass.SecondaryStat == eStat.UNDEFINED ? 0 : (player.Level - 6) / 2 + 1;
			int tertiary = charClass.TertiaryStat == eStat.UNDEFINED ? 0 : (player.Level - 6) / 3 + 1;

			// A normal character has at least the race total plus every gain. The sum of all eight stats
			// is used so that the check does not depend on which stats the class raises.
			int current = raceStats.Keys.Sum(stat => player.GetBaseStat(stat));

			if (current >= raceStats.Values.Sum() + primary + secondary + tertiary)
				return;

			player.ChangeBaseStat(charClass.PrimaryStat, (short)primary);

			if (secondary > 0)
				player.ChangeBaseStat(charClass.SecondaryStat, (short)secondary);

			if (tertiary > 0)
				player.ChangeBaseStat(charClass.TertiaryStat, (short)tertiary);

			player.SaveIntoDatabase();
			player.Out.SendCharStatsUpdate();
			player.Out.SendUpdatePlayer();
			player.Out.SendMessage("Your missing level stat gains have been added.",
				eChatType.CT_Important, eChatLoc.CL_SystemWindow);
		}
	}
}
