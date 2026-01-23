MrQuiz — Telegram Quiz Bot

MrQuiz is a pet project – a Telegram bot for testing quizzes that are generated using AI on any topic. The bot calculates results, tallies scores, and maintains leaderboards.

The project was created as a learning and demonstration tool: it includes working with APIs, databases, user states, and asynchronous logic.

---

## Features

* Quiz generation on any topic (20-50 questions)
* Questions are created using Google AI (Gemini)
* Scoring and point calculation
* Global leaderboard (`/top`)
* Personal statistics (`/stats`)
* Data storage in MySQL
* Support for multiple users simultaneously

---

## Technology stack

* **.NET 8 / C#**
* **Telegram.Bot**
* **MySQL**
* **Google Gemini API**

---

## Project Structure

```
MrQuiz/
├── Program.cs              # Entry point, bot logic
├── DatabaseService.cs      # Interaction with MySQL database
├── GeminiService.cs        # Question generation using AI
├── QuizQuestion.cs         # Question model
├── Player.cs               # Player model
├── ScoreCalculator.cs      # Score calculation logic
├── LeaderboardEntry.cs     # Score entry model
├── appsettings.json        # Configuration (keys, database)
└── README.md
```

---

## How points are calculated

Points depend on:

* the number of questions
* the percentage of correct answers

Example of the logic:

```
correctAnswers * Math.Log2(totalQuestions)
```

The final points are **added** to the `Players.Score` field.

---

## Database

Players table:

```
sql
CREATE TABLE Players (
    Id INT AUTO_INCREMENT PRIMARY KEY,
    ChatId BIGINT UNIQUE NOT NULL,
    Username VARCHAR(255),
    CreatedAt DATETIME DEFAULT NOW(),
    Score INT DEFAULT 0
);
```

---

## Bot Commands

| Command  | Description                 |
| -------- | ------------------------ |
| `/start` | User registration        |
| `/quiz`  | Start a new quiz         |
| `/stop`  | Stop the quiz            |
| `/stats` | Personal statistics      |
| `/top`   | Leaderboard              |
| `/help`  | List of all commands     |
| `report` | Contact the developer    |

---

## Project Setup

1. Clone the repository.
2. Create a MySQL database.
3. Fill in the `appsettings.json`:

```
json
{
  "Telegram": {
    "BotToken": "YOUR_TELEGRAM_TOKEN"
  },
  "GoogleAI": {
    "ApiKey": "YOUR_GOOGLE_AI_KEY"
  },
  "ConnectionStrings": {
    "MySql": "server=localhost;database=mrquiz;user=root;password=pass;"
  }
}
```

4. Launch the project:

```
dotnet run
```

---

## Project Status
Fully completed

---

## Meaning of this project

This project:

* demonstrates backend thinking
* shows how to work with APIs, databases, and asynchronous operations
