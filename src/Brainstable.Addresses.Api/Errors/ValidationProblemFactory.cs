using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Brainstable.Addresses.Errors;

/// <summary>Формирует русскоязычный ответ об ошибках валидации модели запроса.</summary>
public static class ValidationProblemFactory
{
    public static IActionResult FromModelState(ActionContext context)
    {
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var (rawKey, entry) in context.ModelState)
        {
            if (entry.Errors.Count == 0)
            {
                continue;
            }

            var key = NormalizeKey(rawKey);
            var messages = GetMessages(entry, key, rawKey);
            if (!errors.TryGetValue(key, out var target))
            {
                target = [];
                errors[key] = target;
            }

            foreach (var message in messages)
            {
                if (!target.Contains(message, StringComparer.Ordinal))
                {
                    target.Add(message);
                }
            }
        }

        var result = errors.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.ToArray(),
            StringComparer.Ordinal);

        return ApiProblems.Validation(context.HttpContext, result).ToProblemResult();
    }

    private static IEnumerable<string> GetMessages(ModelStateEntry entry, string key, string rawKey)
    {
        foreach (var error in entry.Errors)
        {
            if (key == "body" || error.Exception is JsonException)
            {
                yield return "Тело запроса должно быть корректным JSON-объектом с допустимыми значениями полей.";
                continue;
            }

            if (!string.IsNullOrWhiteSpace(error.ErrorMessage))
            {
                yield return error.ErrorMessage;
                continue;
            }

            yield return "Некорректное значение поля.";
        }

        _ = rawKey;
    }

    private static string NormalizeKey(string rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey) || rawKey == "$")
        {
            return "body";
        }

        var key = rawKey.StartsWith("$.", StringComparison.Ordinal) ? rawKey[2..] : rawKey;
        var segments = key.Split('.', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < segments.Length; i++)
        {
            segments[i] = JsonNamingPolicy.CamelCase.ConvertName(segments[i]);
        }

        return segments.Length == 0 ? "body" : string.Join('.', segments);
    }
}
