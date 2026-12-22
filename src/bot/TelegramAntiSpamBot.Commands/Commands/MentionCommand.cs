namespace TelegramAntiSpamBot.Commands.Commands;

internal sealed class MentionCommand(
    ITelegramBotClient bot,
    IMentionService mentionService,
    IOptions<TelegramBotConfiguration> configuration,
    ILogger<MentionCommand> logger) : ICommand
{
    private static readonly string[] BusyReasons =
    [
        "negotiating a peace treaty with my toaster",
        "explaining recursion to a rubber duck, again",
        "waiting for my coffee to finish compiling",
        "teaching a spreadsheet to follow its dreams",
        "trying to turn it off and on emotionally",
        "mediating a dispute between tabs and spaces",
        "asking my Roomba where it sees itself in five years",
        "training a neural net to fold fitted sheets",
        "debugging a bug that only happens when nobody is looking",
        "helping a semicolon find its place in life",
        "investigating who put pineapple in the production database",
        "optimizing my nap for lower latency",
        "convincing my printer that we're on the same team",
        "putting my emotional baggage in a zip file",
        "giving a pep talk to the one test that always fails",
        "reviewing a pull request from three raccoons in a trench coat",
        "proving to a CAPTCHA that my toaster is human",
        "waiting for the cloud to stop raining on my deploy",
        "resolving a merge conflict with my past self",
        "explaining to a cat why the keyboard is not a chair",
        "rehearsing my apology to the staging server",
        "rebooting my motivational potato",
        "trying to reproduce a bug without summoning it",
        "teaching my calculator to show its work",
        "searching for the mysterious other end of this USB cable"
    ];

    public string Command => "@" + configuration.Value.BotName.TrimStart('@');
    public bool DeleteInvocation => false;

    public bool Matches(string message, string botName) =>
        Command.Length > 1 && message.StartsWith(Command, StringComparison.OrdinalIgnoreCase) &&
        (message.Length == Command.Length || char.IsWhiteSpace(message[Command.Length]));

    public async Task OnCooldownAsync(Message message, TimeSpan retryAfter)
    {
        var seconds = (long)Math.Ceiling(retryAfter.TotalSeconds);
        var wait = seconds >= 60 ? $"{seconds / 60}m {seconds % 60:00}s" : $"{seconds}s";
        var reason = BusyReasons[Random.Shared.Next(BusyReasons.Length)];
        await bot.SendMessage(message.Chat.Id,
            $"Sorry bro, I'm busy {reason}. Try again in {wait}.",
            replyParameters: new ReplyParameters { MessageId = message.MessageId, AllowSendingWithoutReply = true });
    }

    public async Task ProcessAsync(Update update)
    {
        if (update.Message is not { Text: { } text } message || !Matches(text, configuration.Value.BotName))
            return;

        var request = new MentionRequest(text[Command.Length..].Trim(), GetAuthor(message),
            message.ReplyToMessage is { } reply
                ? new HistoryMessageReply(reply.MessageId, GetAuthor(reply), reply.Text ?? reply.Caption ?? string.Empty)
                : null, new MentionConversation(message.Chat.Id, message.MessageId,
                    new DateTimeOffset(message.Date.ToUniversalTime()),
                    message.ReplyToMessage is { } target ? new DateTimeOffset(target.Date.ToUniversalTime()) : null));

        MentionResponse response;
        try
        {
            response = await mentionService.GenerateAsync(request);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to answer mention for chat {chatId}", message.Chat.Id);
            return;
        }

        await bot.SendMessage(message.Chat.Id, TelegramMarkdownFormatter.Format(response.Answer),
            parseMode: Telegram.Bot.Types.Enums.ParseMode.MarkdownV2,
            replyParameters: new ReplyParameters { MessageId = message.MessageId, AllowSendingWithoutReply = true });
    }

    private static MessageFrom? GetAuthor(Message message)
    {
        if (message.SenderChat is { } chat)
            return new MessageFrom(chat.Id, chat.Title ?? string.Empty, chat.Username);

        if (message.From is { } user)
            return new MessageFrom(user.Id,
                string.Join(" ", new[] { user.FirstName, user.LastName }.Where(part => !string.IsNullOrWhiteSpace(part))),
                user.Username);
        return null;
    }
}
