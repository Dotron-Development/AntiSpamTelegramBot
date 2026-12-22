namespace TelegramAntiSpamBot.Commands
{
    internal class CommandProcessor(
        IEnumerable<ICommand> commands,
        TelegramBotConfiguration configuration,
        ITelegramBotClient bot,
        ICommandCallsRepository calls,
        ILogger<CommandProcessor> logger) : ICommandProcessor
    {
        public bool IsCommand(string? message)
        {
            return !string.IsNullOrEmpty(message)
                   && commands.Any(c => c.Matches(message, configuration.BotName));
        }

        public async Task ProcessCommand(Update update)
        {
            if (update.Message is { Text: { } text } message && IsCommand(text))
            {
                var command = commands.First(c => c.Matches(text, configuration.BotName));
                if (command.DeleteInvocation)
                {
                    try
                    {
                        await bot.DeleteMessage(message.Chat.Id, message.Id);
                    }
                    catch (ApiRequestException exception) when (exception.ErrorCode == 400 &&
                        string.Equals(exception.Message, "Bad Request: message to delete not found", StringComparison.OrdinalIgnoreCase))
                    {
                        logger.LogInformation("Command message {messageId} in chat {chatId} is already absent",
                            message.Id, message.Chat.Id);
                    }
                }

                if (command.IsCoolDownCommand)
                {
                    var (acquired, retryAfter) = await calls.TryAcquireAsync(message.Chat.Id, command.Command,
                        DateTimeOffset.UtcNow, configuration.CommandCooldown);
                    if (!acquired)
                    {
                        if (retryAfter is { } remaining)
                        {
                            logger.LogInformation("Skipping command {command} for chat {chatId}: cooldown ends in {remaining}",
                                command.Command, message.Chat.Id, remaining);
                            await command.OnCooldownAsync(message, remaining);
                        }
                        else
                        {
                            logger.LogInformation("Skipping command {command} for chat {chatId}: concurrent acquisition conflict",
                                command.Command, message.Chat.Id);
                        }
                        return;
                    }
                }
                await command.ProcessAsync(update);
            }
        }
    }
}
