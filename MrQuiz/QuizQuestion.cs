using System.Text.Json.Serialization;

namespace MrQuiz
{
    public class QuizQuestion
    {
        [JsonPropertyName("question")]
        public string Question { get; set; } = "";

        [JsonPropertyName("options")]
        public List<string> Options { get; set; } = new();

        [JsonPropertyName("correct_index")]  
        public int CorrectIndex { get; set; }

        public byte QuestionNumber { get; set; }
        public int Points { get; set; }
        public int QuizzesCompleted { get; set; }
    }
}