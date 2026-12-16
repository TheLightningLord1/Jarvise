using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyJarvis.AI
{
    public record ConversationTurn(string Role, string Content); 
    public interface IAiProvider
    {
        Task<AiPlan> GenerateAsync(
            string systemPrompt,
            IReadOnlyList<ConversationTurn> history,
            string userMessage,
            CancellationToken cancellationToken = default);
      
        Task<AiPlan> GenerateWithImageAsync(
            string systemPrompt,
            string question,
            byte[] imageBytes,
            string mediaType = "image/png",
            CancellationToken cancellationToken = default);
    }
}
