using Roguelike.Core.Game.Characters.NPCs;
using Roguelike.Core.Game.Quests;

namespace Roguelike.Console.Rendering.Characters;

public static class ConsoleRendererCharacter
{
    public const char Player = '@';
    public const char Treasure = '$';
        
    public const char Enemy = 'E';
    public const char Boss = 'B';

    public const char Mercenary = 'é';

    public const char FreshCorpse = '%';
    public const char RottenCorpse = '~';

    public static char GetQuestPointCharacter(QuestPointKind kind) => kind switch
    {
        QuestPointKind.WolfTrap => '^',
        QuestPointKind.Altar => '+',
        QuestPointKind.Prisoner => 'è',
        QuestPointKind.Bait => '*',
        _ => '?'
    };

    public static char GetNpcCharacter(NpcId npcId)
    {
        return npcId switch
        {
            NpcId.Armin => 'â',
            NpcId.Ichem => 'î',
            NpcId.Eber => 'ê',
            NpcId.Omana => 'ô',
            NpcId.Urd => 'ù',
            NpcId.Ylva => 'ÿ',
            NpcId.Morvane => 'ö',
            NpcId.Siv => 'ï',
            NpcId.Corvin => 'ò',
            NpcId.Malek => 'ä',
            NpcId.Vezrith => 'ë',
            NpcId.Halvar => 'å',
            NpcId.Elena => 'è',
            _ => '?'
        };
    }
}
