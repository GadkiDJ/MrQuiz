using System.Text;
using System.Text.Json;


namespace MrQuiz.Services
{
    public class GoogleAIService : IDisposable
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _modelName;

        private const string API_URL =
            "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent";

        public GoogleAIService(string apiKey, string modelName = "gemini-2.5-flash-lite")
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new ArgumentException("GoogleAI ApiKey не задан");

            _apiKey = apiKey;
            _modelName = modelName;

            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(300)
            };
        }

    
        public async Task<List<QuizQuestion>> GenerateQuizAsync(
            long chatId,
            string topic,
            int questionsCount)
        {
            var prompt = $@"
Ты генератор квизов.

ФОРМАТ ОТВЕТА (строго JSON):
[
  {{
    ""question"": ""текст вопроса"",
    ""options"": [""вариант 1"", ""вариант 2"", ""вариант 3"", ""вариант 4""],
    ""correct_index"": N
  }}
]

ПРАВИЛА:
1. Только валидный JSON. Никакого текста вне JSON.
2. Строго {questionsCount} вопросов. Ни больше ни меньше.
3. Всегда 4 варианта ответа.
4. correct_index от 0 до 3.
5. Только русский язык.
6. Используй общеизвестные и проверяемые факты.
7. Если сомневаешься — верни [].

ТЕМА КВИЗА: {topic}
";

            var request = new
            {
                contents = new[]
                {
                    new
                    {
                        role = "user",
                        parts = new[] { new { text = prompt } }
                    }
                },
                generationConfig = new
                {
                    temperature = 0.6,
                    maxOutputTokens = 12000,
                    topP = 0.95,
                    topK = 40
                }
            };

            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var url = $"{string.Format(API_URL, _modelName)}?key={_apiKey}";

            var response = await _httpClient.PostAsync(url, content);
            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync();

            using var doc = JsonDocument.Parse(responseJson);

            var text = doc
                .RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

            if (string.IsNullOrWhiteSpace(text))
                return new List<QuizQuestion>();

            text = ExtractJsonArray(text);

            return JsonSerializer.Deserialize<List<QuizQuestion>>(text)
                   ?? new List<QuizQuestion>();
        }

        private static string ExtractJsonArray(string text)
        {
            var start = text.IndexOf('[');
            var end = text.LastIndexOf(']');

            if (start < 0 || end <= start)
                return "[]";

            return text[start..(end + 1)];
        }

        public void Dispose()
        {
            _httpClient.Dispose();
        }
    }
}
