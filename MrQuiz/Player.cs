using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MrQuiz
{
    internal class Player
    {
       public long ChatId { get; set; }
       public string Username { get; set; } = "";
       public int TotalScore { get; set; }

       public int QuizzesCompleted { get; set; }

       public DateTime RegistrateDate { get; set; } = DateTime.Now;

    }
}
