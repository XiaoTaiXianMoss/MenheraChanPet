namespace MenheraChanPet;

/// <summary>Metadata for one expression, mirroring android/.../Expressions.kt.</summary>
public sealed record Expression(
    string Key,
    string Name,
    string Phrase,
    string SpriteUri,
    string BlinkUri,
    string BubbleUri);

public static class Expressions
{
    public const int DefaultIndex = 0;
    public const int PatIndex = 6;
    public const string PatBubbleUri = "pack://application:,,,/Assets/bubble_pat.png";

    private static string P(string name) => $"pack://application:,,,/Assets/{name}.png";

    public static readonly IReadOnlyList<Expression> All = new[]
    {
        new Expression("happy", "开心", "今天也要元气满满哦！",
            P("pet_happy"), P("pet_happy_blink"), P("bubble_happy")),
        new Expression("wink", "眨眼", "偷偷告诉你，最喜欢你啦～",
            P("pet_wink"), P("pet_wink_blink"), P("bubble_wink")),
        new Expression("curious", "好奇", "咦？你在忙什么呀？",
            P("pet_curious"), P("pet_curious_blink"), P("bubble_curious")),
        new Expression("surprised", "惊喜", "哇！你终于来看胡桃啦！",
            P("pet_surprised"), P("pet_surprised_blink"), P("bubble_surprised")),
        new Expression("sleepy", "困困", "哈欠…胡桃要打盹啦…",
            P("pet_sleepy"), P("pet_sleepy"), P("bubble_sleepy")),
        new Expression("bunny", "兔耳", "兔耳胡桃，蹦蹦跳跳来啦！",
            P("pet_bunny"), P("pet_bunny_blink"), P("bubble_bunny")),
        new Expression("love", "贴贴", "贴贴！给你一颗小心心～",
            P("pet_love"), P("pet_love_blink"), P("bubble_love")),
        new Expression("cool", "酷酷", "胡桃是桌面最靓的崽。",
            P("pet_cool"), P("pet_cool"), P("bubble_cool")),
        // Extra stickers imported from the QQ channel sprite set (text-only bubbles).
        new Expression("point", "指点", "说的就是你哦！",
            P("pet_point"), P("pet_point"), ""),
        new Expression("cheeky", "比心", "偷偷给你比个心～",
            P("pet_cheeky"), P("pet_cheeky"), ""),
        new Expression("blank", "呆住", "诶…？脑子放空啦…",
            P("pet_blank"), P("pet_blank"), ""),
        new Expression("cheerful", "开心笑", "和你在一起最开心啦！",
            P("pet_cheerful"), P("pet_cheerful"), ""),
        new Expression("hopeful", "期待", "快告诉我嘛～",
            P("pet_hopeful"), P("pet_hopeful"), ""),
        new Expression("puppy", "小狗", "汪汪！胡桃是可爱小狗～",
            P("pet_puppy"), P("pet_puppy"), ""),
        new Expression("sulk", "委屈", "呜…有点小委屈…",
            P("pet_sulk"), P("pet_sulk"), ""),
        new Expression("spirit", "灵魂出窍", "魂儿都飘走啦…",
            P("pet_spirit"), P("pet_spirit"), ""),
        new Expression("dash", "冲呀", "冲呀冲呀～！",
            P("pet_dash"), P("pet_dash"), ""),
        new Expression("starry", "星星眼", "哇！好厉害呀！",
            P("pet_starry"), P("pet_starry"), ""),
        new Expression("puzzled", "疑惑", "咦？怎么啦？",
            P("pet_puzzled"), P("pet_puzzled"), ""),
        new Expression("hello", "打招呼", "嗨～今天也要开心哦！",
            P("pet_hello"), P("pet_hello"), ""),
        new Expression("tired", "累瘫", "呜…胡桃没电了…",
            P("pet_tired"), P("pet_tired"), ""),
        new Expression("shy", "害羞", "别、别一直看胡桃啦…",
            P("pet_shy"), P("pet_shy"), ""),
        new Expression("drowsy", "犯困", "呼啊…困得流口水了…",
            P("pet_drowsy"), P("pet_drowsy"), ""),
        new Expression("bunny_up", "兔耳举手", "兔耳胡桃，举高高！",
            P("pet_bunny_up"), P("pet_bunny_up"), ""),
        new Expression("hooray", "欢呼", "好耶！太棒啦！",
            P("pet_hooray"), P("pet_hooray"), ""),
        new Expression("run", "飞奔", "胡桃来啦～让一让让一让！",
            P("pet_run"), P("pet_run"), ""),
    };

    public static int Clamp(int index) => ((index % All.Count) + All.Count) % All.Count;
}
