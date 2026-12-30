using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyAIPet.Services.Interfaces;

public interface IChatService
{
    Task<List<string>> SendMessageWithHistoryAsync(string userMessage, CancellationToken cancellationToken = default);

    Task<List<ChatHistoryMessage>> GetHistoryAsync(int limit = 50, CancellationToken cancellationToken = default);

    // TODO: 情绪驱动立绘切换
    event Action<string, int>? OnEmotionChanged;  // (emotion, affection)
}

public class ChatHistoryMessage
{
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
}
