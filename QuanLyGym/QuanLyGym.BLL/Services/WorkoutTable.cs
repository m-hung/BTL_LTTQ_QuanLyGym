using System.Text.RegularExpressions;

namespace QuanLyGym.BLL.Services;

public sealed record WorkoutExercise(string Name, int Sets, string Reps, int RestSeconds, string? Note);

public sealed record WorkoutDay(string Title, WorkoutExercise[] Exercises);

public static class WorkoutTable
{
    private const string Header = "| Bài tập | Hiệp | Số lần / thời lượng | Nghỉ (giây) | Ghi chú |";
    private const string Divider = "| --- | --- | --- | --- | --- |";

    public static bool IsValid(WorkoutDay[]? days) => days is { Length: > 0 and <= 7 } &&
        days.All(day => day != null && !string.IsNullOrWhiteSpace(day.Title) && day.Exercises is { Length: > 0 and <= 25 } &&
            day.Exercises.All(ValidExercise));

    public static bool ValidExercise(WorkoutExercise? exercise) => exercise != null &&
        !string.IsNullOrWhiteSpace(exercise.Name) && exercise.Sets is >= 1 and <= 20 &&
        !string.IsNullOrWhiteSpace(exercise.Reps) && exercise.RestSeconds is >= 0 and <= 600;

    public static bool HasExactTargets(WorkoutExercise exercise)
    {
        var targets = exercise.Reps.Split(';', StringSplitOptions.TrimEntries);
        return targets.Length == exercise.Sets && targets.All(target =>
            Regex.IsMatch(target, @"^[1-9]\d{0,3}\s*(?:lần(?:\s+mỗi\s+bên)?|giây|phút)$", RegexOptions.IgnoreCase));
    }

    public static string DescribeSets(WorkoutExercise exercise)
    {
        var targets = exercise.Reps.Split(';', StringSplitOptions.TrimEntries);
        if (targets.Length != exercise.Sets)
            targets = Enumerable.Repeat(exercise.Reps, exercise.Sets).ToArray();
        return string.Join(Environment.NewLine, targets.Select((target, index) => $"Hiệp {index + 1}: {target}"));
    }

    public static string Write(IEnumerable<WorkoutDay> days) => string.Join("\n\n", days.Select(day =>
        $"## {Cell(day.Title)}\n{Header}\n{Divider}\n" + string.Join("\n", day.Exercises.Select(exercise =>
            $"| {Cell(exercise.Name)} | {exercise.Sets} | {Cell(exercise.Reps)} | {exercise.RestSeconds} | {Cell(exercise.Note)} |"))));

    public static WorkoutDay[] Read(string content)
    {
        var sections = Regex.Split(content.Trim(), @"(?m)(?=^## )").Where(s => !string.IsNullOrWhiteSpace(s));
        var days = new List<WorkoutDay>();
        foreach (var section in sections)
        {
            var lines = section.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (lines.Length < 4 || !lines[0].StartsWith("## ") || lines[1] != Header || lines[2] != Divider) return [];
            var exercises = new List<WorkoutExercise>();
            foreach (var line in lines.Skip(3))
            {
                var cells = line.Split('|', StringSplitOptions.TrimEntries);
                if (cells.Length != 7 || cells[0] != "" || cells[^1] != "" ||
                    !int.TryParse(cells[2], out int sets) || !int.TryParse(cells[4], out int rest)) return [];
                exercises.Add(new WorkoutExercise(cells[1], sets, cells[3], rest, cells[5]));
            }
            days.Add(new WorkoutDay(lines[0][3..], exercises.ToArray()));
        }
        var result = days.ToArray();
        return IsValid(result) ? result : [];
    }

    private static string Cell(string? text) => (text ?? "").Replace('|', '｜').Replace('\r', ' ').Replace('\n', ' ').Trim();
}
