using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MrQuiz.Services
{
    public static class ScoreCalculator
    {
        public static int Calculate(int totalQuestions, int correctAnswers)
        {
            if (totalQuestions == 0 || correctAnswers == 0)
                return 0;

            return (int)Math.Round(
                correctAnswers * Math.Log2(totalQuestions)
            );
        }
    }
}

