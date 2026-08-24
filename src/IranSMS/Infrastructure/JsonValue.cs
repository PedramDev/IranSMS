using System;
using Newtonsoft.Json.Linq;

namespace IranSMS.Infrastructure
{
    internal static class JsonValue
    {
        public static bool IsTruthy(JToken? token)
        {
            if (token == null || token.Type == JTokenType.Null || token.Type == JTokenType.Undefined)
            {
                return false;
            }

            if (token.Type == JTokenType.Boolean)
            {
                return token.Value<bool>();
            }

            string value = token.ToString();
            return value.Equals("1", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("success", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("ok", StringComparison.OrdinalIgnoreCase);
        }

        public static string? FirstString(JToken? json, params string[] paths)
        {
            if (json == null || paths == null)
            {
                return null;
            }

            foreach (string path in paths)
            {
                JToken? token = json.SelectToken(path, false);
                if (token == null || token.Type == JTokenType.Null || token.Type == JTokenType.Undefined)
                {
                    continue;
                }

                string value = token.ToString();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }

            return null;
        }
    }
}
