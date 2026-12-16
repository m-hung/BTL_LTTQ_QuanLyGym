using System.Text.RegularExpressions;

namespace QuanLyGym.BLL.Services;

public static class TrainingPlanText
{
    private static readonly Regex InlineList = new(@"(?<=\S)[ \t]*(?=(?<!\*)\*(?!\*)[ \t]+)|(?<=\*\*)(?=\*(?!\*)[ \t]+)|(?<=[.!?:])(?=\*\*\s*\d+[.)][ \t])");
    private static readonly Regex Section = new(
        @"(?im)^[ \t]*(?:#{1,6}\s+|[-*•]\s+)?(?:\*\*\s*)?(?:\d+[.)]\s*)?(?:gợi ý\s+ăn uống(?:\s+thực tế)?|(?:gợi ý\s+)?(?:chế độ\s+)?dinh dưỡng|thực đơn(?:\s+gợi ý)?|kế hoạch\s+ăn uống)\s*(?:\([^\r\n)]*\))?[ \t]*(?:\*\*)?[ \t]*(?::[ \t]*(?:\*\*)?|(?=\r?$))[ \t]*");

    public static (string Workout, string Nutrition) Split(string content, string nutrition)
    {
        var workout = Normalize(content);
        var meals = Normalize(nutrition);
        var section = Section.Match(workout);
        if (!section.Success) return (workout, meals);

        var details = workout[(section.Index + section.Length)..].Trim();
        if (meals.Length > 0) return (workout[..section.Index].TrimEnd(), meals);
        return details.Length == 0 ? (workout, "") : (workout[..section.Index].TrimEnd(), details);
    }

    private static string Normalize(string text)
    {
        var lines = InlineList.Replace(text.Replace("\r\n", "\n").Replace('\r', '\n'), "\n");
        return lines.Trim();
    }
}
