using Roguelike.Core.Game.Levels;
using Roguelike.Core.Properties.i18n;

namespace Roguelike.Core.Game.Characters.NPCs.Dialogues.Texts;

public static partial class NpcDialogues
{
    public static void BuildForElena(Npc npc, LevelManager level)
    {
        var player = level.Player;

        var root = new DialogueNode { Text = () => Messages.Get("ElenaIntro") };
        root.Options.Add(new DialogueOption
        {
            Label = Messages.Get("ElenaHealForFree"),
            Action = () =>
            {
                if (!player.CanBeHealedByNpcs) return Messages.Get("UndeadCannotBeHealed");
                if (player.LifePoint >= player.MaxLifePoint) return Messages.AlreadyFullHealth;

                return Messages.Format("ElenaHealed", player.Heal(player.MaxLifePoint));
            }
        });
        root.Options.Add(new DialogueOption { Label = Messages.Goodbye });
        npc.Root = root;
    }
}
