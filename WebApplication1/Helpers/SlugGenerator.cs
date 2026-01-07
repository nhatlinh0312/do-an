namespace WebApplication1.Helpers
{

    public static class SlugGenerator
    {

        public static string Generate(string text)
        {
            return text.ToLower()
                       .Replace(" ", "-")
                       .Replace("&", "and")
                       .Replace(".", string.Empty)
                       .Replace(",", string.Empty)
                       .Replace("!", string.Empty)
                       .Replace("?", string.Empty)
                       .Replace("--", "-")
                       .Trim('-');
        }
    }
}