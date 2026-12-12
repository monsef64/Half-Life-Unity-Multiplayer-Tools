using System.Collections.Generic;
using System.Text;

namespace HalfLifeTools.BspMapImporter.Bsp
{
    /// <summary>
    /// Parses GoldSrc BSP LUMP_ENTITIES ASCII key-value text into structured BspEntityData entries.
    /// </summary>
    public static class BspEntityParser
    {
        public static List<BspEntityData> Parse(string entityText)
        {
            var entities = new List<BspEntityData>();
            if (string.IsNullOrEmpty(entityText))
                return entities;

            int i = 0;
            int len = entityText.Length;

            while (i < len)
            {
                SkipWhitespaceAndComments(entityText, ref i);
                if (i >= len)
                    break;

                if (entityText[i] != '{')
                {
                    i++;
                    continue;
                }

                i++; // skip '{'
                var entity = new BspEntityData();

                while (i < len)
                {
                    SkipWhitespaceAndComments(entityText, ref i);
                    if (i >= len)
                        break;

                    if (entityText[i] == '}')
                    {
                        i++;
                        break;
                    }

                    string key = ReadToken(entityText, ref i);
                    SkipWhitespaceAndComments(entityText, ref i);
                    if (i >= len || entityText[i] == '}')
                        break;

                    string value = ReadToken(entityText, ref i);
                    if (!string.IsNullOrEmpty(key))
                    {
                        entity.Properties[key] = value ?? string.Empty;
                        if (string.Equals(key, "classname", System.StringComparison.OrdinalIgnoreCase))
                            entity.ClassName = value;
                    }
                }

                entities.Add(entity);
            }

            return entities;
        }

        private static void SkipWhitespaceAndComments(string text, ref int i)
        {
            int len = text.Length;
            while (i < len)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c) || c == '\0')
                {
                    i++;
                    continue;
                }

                if (c == '/' && i + 1 < len && text[i + 1] == '/')
                {
                    i += 2;
                    while (i < len && text[i] != '\n' && text[i] != '\r')
                        i++;
                    continue;
                }

                break;
            }
        }

        private static string ReadToken(string text, ref int i)
        {
            int len = text.Length;
            if (i >= len)
                return string.Empty;

            var sb = new StringBuilder();
            if (text[i] == '"')
            {
                i++;
                while (i < len && text[i] != '"')
                {
                    sb.Append(text[i]);
                    i++;
                }
                if (i < len && text[i] == '"')
                    i++;
                return sb.ToString();
            }

            while (i < len && !char.IsWhiteSpace(text[i]) && text[i] != '}' && text[i] != '{')
            {
                sb.Append(text[i]);
                i++;
            }
            return sb.ToString();
        }
    }
}
