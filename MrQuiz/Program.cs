using Microsoft.Extensions.Configuration;
using MrQuiz.Services;
using System.Collections.Concurrent;
using System.Text;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace MrQuiz
{
    class Program
    {
        private enum UserState
        {
            None,
            AwaitingTopic,
            AwaitingQuestionCount
        }

        private static readonly ConcurrentDictionary<long, UserState> _userStates = new();
        private static readonly ConcurrentDictionary<long, string> _userTopics = new();
        private static readonly ConcurrentDictionary<long, ActiveQuiz> _activeQuizzes = new();
        private static GoogleAIService _aiService;

        private class ActiveQuiz
        {
            public string Topic { get; set; } = "";
            public List<QuizQuestion> Questions { get; set; } = new();
            public int CurrentQuestionIndex { get; set; } = 0;
            public int Score { get; set; } = 0;
        }

        static async Task Main()
        {
            try
            { 
            var config = new ConfigurationBuilder()
                 .SetBasePath(Directory.GetCurrentDirectory())
                 .AddJsonFile("appsettings.json", optional: false)
                 .AddJsonFile("appsettings.Development.json", optional: true)
                 .AddEnvironmentVariables()
                 .Build();

            var connStr = config.GetConnectionString("MySql");
            if (string.IsNullOrWhiteSpace(connStr))
            {
                throw new Exception("Строка подключения к БД не задана");
            }

            var db = new DatabaseService(connStr);




                var apiKey = config["GoogleAI:ApiKey"];

                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    throw new Exception("GoogleAI ApiKey не задан (GoogleAI:ApiKey или GEMINI_API_KEY)");
                }

                _aiService = new GoogleAIService(apiKey);

                db.TestConnection();

                var botToken = config["Telegram:BotToken"];

                if (string.IsNullOrWhiteSpace(botToken))
                {
                    throw new Exception("Telegram BotToken не задан");
                }

                var botClient = new TelegramBotClient(botToken);
                botClient.StartReceiving(
                    async (client, update, token) =>
                    {
                        try
                        {
                            if (update.Message is { } message)
                            {
                                await HandleMessage(client, message, db, token);
                            }
                            else if (update.CallbackQuery is { } callback && callback.Message != null)
                            {
                                await HandleCallbackQuery(client, callback, db, token);
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"Ошибка обработки обновления: {ex.Message}\n{ex.StackTrace}");
                        }
                    },
                    (client, exception, token) =>
                    {
                        Console.WriteLine($"Ошибка получения обновлений: {exception.Message}");
                        return Task.CompletedTask;
                    }
                );

                Console.WriteLine("Бот запущен. Нажмите Enter для выхода...");
                Console.ReadLine();
                _aiService?.Dispose();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка инициализации: {ex.Message}");
                return;
            }
        }

        private static async Task HandleMessage(
            ITelegramBotClient client,
            Message message,
            DatabaseService db,
            CancellationToken token)
        {
            long chatId = message.Chat.Id;
            var text = message.Text?.Trim() ?? "";
            if (_userStates.TryGetValue(chatId, out var state) && state == UserState.AwaitingTopic)
            {
                if (string.IsNullOrWhiteSpace(text) || text.StartsWith("/"))
                {
                    await client.SendMessage(
                        chatId: chatId,
                        text: "Пожалуйста, введите тему для квиза текстом.\nНапример: История Древнего Рима",
                        cancellationToken: token);
                    return;
                }

                _userTopics[chatId] = text;
                _userStates[chatId] = UserState.AwaitingQuestionCount;

                await client.SendMessage(
                    chatId: chatId,
                    text: $"✅ Тема: *{text}*\n\nСколько вопросов должно быть в квизе? (от 20 до 50)\nОтправьте число:",
                    parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown,
                    cancellationToken: token);
                return;
            }

            if (_userStates.TryGetValue(chatId, out state) && state == UserState.AwaitingQuestionCount)
            {
                if (int.TryParse(text, out int count) && count >= 20 && count <= 50)
                {
                    _userStates.TryRemove(chatId, out _);

                    string topic = "";
                    if (_userTopics.TryRemove(chatId, out var topicValue))
                    {
                        topic = topicValue;
                    }

                    var loadingMsg = await client.SendMessage(
                        chatId: chatId,
                        text: $"🔄 *Генерация квиза...*\n\nТема: {topic}\nВопросов: {count}\n\n⚠️ Это может занять до 5 минут...",
                        parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown,
                        cancellationToken: token);

                    try
                    {
                        var questions = await _aiService.GenerateQuizAsync(chatId, topic, count);

                        if (questions.Count == 0)
                        {
                            await client.EditMessageText(
                                chatId: chatId,
                                messageId: loadingMsg.MessageId,
                                text: "❌ Не удалось сгенерировать вопросы по этой теме.\nПопробуйте другую тему или уточните запрос.",
                                cancellationToken: token);
                            return;
                        }

                        var activeQuiz = new ActiveQuiz
                        {
                            Topic = topic,
                            Questions = questions,
                            CurrentQuestionIndex = 0,
                            Score = 0
                        };

                        _activeQuizzes[chatId] = activeQuiz;

                        await client.EditMessageText(
                            chatId: chatId,
                            messageId: loadingMsg.MessageId,
                            text: $"✅ *Квиз готов!*\n\nТема: {topic}\nВопросов: {questions.Count}\n\nНачинаем:",
                            parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown,
                            cancellationToken: token);

                        await Task.Delay(1000, token);
                        await ShowQuestion(client, chatId, activeQuiz,db, token);
                    }
                    catch (Exception ex)
                    {
                        await client.EditMessageText(
                            chatId: chatId,
                            messageId: loadingMsg.MessageId,
                            text: $"❌ *Ошибка генерации*\n\n{ex.Message}\n\nПопробуйте другую тему с командой /quiz",
                            parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown,
                            cancellationToken: token);
                        Console.WriteLine(ex);

                    }
                }
                else
                {
                    await client.SendMessage(
                        chatId: chatId,
                        text: "Пожалуйста, введите число от 20 до 50.",
                        cancellationToken: token);
                }
                return;
            }

            switch (text)
            {
                case "/stop":
                    {
                        bool wasInProcess =
                            _userStates.ContainsKey(chatId) ||
                            _activeQuizzes.ContainsKey(chatId);
                            _userStates.TryRemove(chatId, out _);
                            _userTopics.TryRemove(chatId, out _);
                            _activeQuizzes.TryRemove(chatId, out _);


                        await client.SendMessage(
                            chatId: chatId,
                            text: wasInProcess
                                ? "⛔ *Квиз остановлен.*\n\nВы вернулись в главное меню.\nНапишите /quiz чтобы начать заново."
                                : "ℹ️ Сейчас нет активного квиза.\n\nНапишите /quiz чтобы создать новый.",
                            parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown,
                            cancellationToken: token);

                        break;
                    }
                case "/start":
                    db.EnsurePlayerAccount(chatId, message.Chat.Username ?? "Unknown");

                    await client.SendMessage(
                        chatId: chatId,
                        text: $"Привет, {message.Chat.FirstName}! Я Mr.Quiz.\n\n" +
                              "Напиши /quiz чтобы создать квиз на любую тему!",
                        cancellationToken: token);
                    break;

                case "/quiz":
                    _userStates.TryRemove(chatId, out _);
                    _userTopics.TryRemove(chatId, out _);
                    _activeQuizzes.TryRemove(chatId, out _);

                    _userStates[chatId] = UserState.AwaitingTopic;

                    await client.SendMessage(
                        chatId: chatId,
                        text: "🎯 *Создание квиза*\n\nНа какую тему сделать квиз?\n\nПримеры:\n• История Древнего Рима\n• Программирование на C#\n• Фильмы Marvel\n• География Европы",
                        parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown,
                        cancellationToken: token);
                    break;

                case "/stats":
                    int score = db.GetScore(message.Chat.Id);
                    if (score > 0)
                    await client.SendMessage(
                        message.Chat.Id,                    
                        $"🏅 Ваш счёт: {score}"
                    );
                    else
                        await client.SendMessage(
                        message.Chat.Id,
                        $"📊Ваша статистика пока пуста"
                    );
                    break;
                case "/top":
                    {
                        var top = db.GetTopPlayers();

                        if (top.Count == 0)
                        {
                            await client.SendMessage(
                                message.Chat.Id,
                                "Пока нет лидеров 😴"
                            );
                            return;
                        }

                        var sb = new StringBuilder();
                        sb.AppendLine("🏆 Топ игроков:\n");

                        for (int i = 0; i < top.Count; i++)
                        {
                            sb.AppendLine(
                                $"{i + 1}. {top[i].Username} — {top[i].Score}"
                            );
                        }

                        await client.SendMessage(message.Chat.Id, sb.ToString());
                        break;
                    }


                case "/help":
                    await client.SendMessage(
                        chatId: message.Chat.Id,
                        text: $"ℹ️ Помощь\n\n" +
                              "/start - Начать работу с ботом\n" +
                              "/quiz - Создать новый квиз\n" +
                              "/stop - остановить квиз\n" +
                              "/stats - Показать статистику\n" +
                              "/top - Показать лучших игроков\n" +
                              "/report - Связь с разработчиком\n" +
                              "/help - Показать это сообщение",
                        parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown,
                        cancellationToken: token);
                    break;

                case "/report":
                    await client.SendMessage(
                        chatId: message.Chat.Id,
                        text: "👨‍💻 Разработчик: @GadkiDJ\n\n" +
                              "Сообщите об ошибках или предложите улучшения!",
                        cancellationToken: token);
                    break;

                case "/cleanup":
                    if (chatId == 1339453011)
                    {
                        _userTopics.Clear();
                        _activeQuizzes.Clear();

                        await client.SendMessage(
                            chatId: chatId,
                            text: "✅ Память очищена.",
                            cancellationToken: token);
                    }
                    break;
                case "/clearstates":
                    if(chatId == 1339453011)
                    {
                        _userStates.Clear();
                        await client.SendMessage(
                            chatId: chatId,
                            text: "✅ Статистика всех игроков очищена",
                            cancellationToken: token);
                    }
                    break;
                default:
                    if (!text.StartsWith("/"))
                    {
                        await client.SendMessage(
                            chatId: chatId,
                            text: $"ℹ️ Помощь\n\n" +
                              "/start - Начать работу с ботом\n" +
                              "/quiz - Создать новый квиз\n" +
                              "/stop - остановить квиз\n" +
                              "/stats - Показать статистику\n" +
                              "/top - Показать лучших игроков\n" +
                              "/report - Связь с разработчиком\n" +
                              "/help - Показать это сообщение",
                            cancellationToken: token);
                    }
                    break;
            }
        }

        private static async Task ShowQuestion(
            ITelegramBotClient client,
            long chatId,
            ActiveQuiz quiz,
            DatabaseService db,
            CancellationToken token)
        {
            if (quiz.CurrentQuestionIndex >= quiz.Questions.Count)
            {
                int points = ScoreCalculator.Calculate(
                quiz.Questions.Count,
                quiz.Score);
                db.AddScore(chatId, points);

                await client.SendMessage(
                    chatId: chatId,
                    text: $"🎉 *Квиз завершен!*\n\n" +
                          $"Тема: {quiz.Topic}\n" +
                          $"Ваш результат: {quiz.Score}/{quiz.Questions.Count}\n" +
                          $"Процент правильных: {(double)quiz.Score / quiz.Questions.Count * 100:0}%\n\n" +
                          $"Напишите /quiz для создания нового квиза!",
                    parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown,
                    cancellationToken: token);

                _activeQuizzes.TryRemove(chatId, out _);
                _userStates.TryRemove(chatId, out _);
                _userTopics.TryRemove(chatId, out _);


                return;
            }

            var question = quiz.Questions[quiz.CurrentQuestionIndex];
            var buttons = new List<InlineKeyboardButton[]>();

            for (int i = 0; i < question.Options.Count; i++)
            {
                var buttonText = $"{i + 1}. {question.Options[i]}";
                var callbackData = $"answer_{quiz.CurrentQuestionIndex}_{i}";

                buttons.Add(new[] { InlineKeyboardButton.WithCallbackData(buttonText, callbackData) });
            }

            var keyboard = new InlineKeyboardMarkup(buttons);

            await client.SendMessage(
                chatId: chatId,
                text: $"*Вопрос {quiz.CurrentQuestionIndex + 1}/{quiz.Questions.Count}*\n\n{question.Question}",
                parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown,
                replyMarkup: keyboard,
                cancellationToken: token);
        }

        private static async Task HandleCallbackQuery(
            ITelegramBotClient client,
            CallbackQuery callback,
            DatabaseService db,
            CancellationToken token)
        {
            long chatId = callback.Message!.Chat.Id;

            if (!_activeQuizzes.TryGetValue(chatId, out var quiz))
            {
                await client.AnswerCallbackQuery(
                    callbackQueryId: callback.Id,
                    text: "Квиз не найден. Начните новый с /quiz",
                    cancellationToken: token);
                return;
            }

            var data = callback.Data;

            if (data!.StartsWith("answer_"))
            {
                var parts = data.Split('_');
                if (parts.Length == 3 &&
                    int.TryParse(parts[1], out int questionIndex) &&
                    int.TryParse(parts[2], out int answerIndex))
                {
                    if (questionIndex != quiz.CurrentQuestionIndex)
                    {
                        await client.AnswerCallbackQuery(
                            callbackQueryId: callback.Id,
                            text: "Этот вопрос уже устарел",
                            cancellationToken: token);
                        return;
                    }

                    var question = quiz.Questions[questionIndex];
                    bool isCorrect = answerIndex == question.CorrectIndex;

                    await client.AnswerCallbackQuery(
                        callbackQueryId: callback.Id,
                        text: isCorrect ? "✅ Правильно!" : "❌ Неправильно",
                        cancellationToken: token);

                    if (isCorrect) quiz.Score++;

                    try
                    {
                        await client.EditMessageReplyMarkup(
                            chatId: chatId,
                            messageId: callback.Message.MessageId,
                            replyMarkup: null,
                            cancellationToken: token);
                    }
                    catch
                    {
                        // Игнорируем ошибку если сообщение уже изменено
                    }

                    string correctAnswer = question.Options[question.CorrectIndex];
                    await client.SendMessage(
                        chatId: chatId,
                        text: isCorrect ?
                            $"✅ *Верно!*\nПравильный ответ: {correctAnswer}" :
                            $"❌ *Неверно*\nПравильный ответ: {correctAnswer}",
                        parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown,
                        cancellationToken: token);
                        quiz.CurrentQuestionIndex++;

                    await Task.Delay(1500, token);

                    await ShowQuestion(client, chatId, quiz, db, token);
                }
            }
        }
    }
}