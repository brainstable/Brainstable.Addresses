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
            if (!errors.TryGetValue(key, out var target))
            {
                target = [];
                errors[key] = target;
            }

            foreach (var error in entry.Errors)
            {
                var message = GetMessage(error, key);
                if (!target.Contains(message, StringComparer.Ordinal))
                {
                    target.Add(message);
                }
            }
        }

        // При ошибке десериализации MVC иногда дублирует общую ошибку параметра запроса.
        if (errors.Count > 1 && errors.ContainsKey("body"))
        {
            errors.Remove("body");
        }

        var result = errors.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.ToArray(),
            StringComparer.Ordinal);

        return ApiProblems.Validation(context.HttpContext, result).ToProblemResult();
    }

    private static string GetMessage(ModelError error, string key)
    {
        var message = error.ErrorMessage;
        var isFrameworkMessage =
            error.Exception is JsonException ||
            string.IsNullOrWhiteSpace(message) ||
            message.StartsWith("The ", StringComparison.Ordinal) ||
            message.Contains("JSON", StringComparison.Ordinal) ||
            message.Contains("request field is required", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("non-empty request body", StringComparison.OrdinalIgnoreCase);

        if (!isFrameworkMessage)
        {
            return message;
        }

        return key switch
        {
            "address" => "Укажите корректный адрес строкой длиной от 1 до 500 символов.",
            "minPrecision" =>
                "Недопустимое значение минимальной точности. Допустимые значения: " +
                "unknown, country, region, district, locality, street, house.",
            _ => "Тело запроса должно быть корректным JSON-объектом с допустимыми значениями полей.",
        };
    }

    private static string NormalizeKey(string rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey) || rawKey is "$" or "request")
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
