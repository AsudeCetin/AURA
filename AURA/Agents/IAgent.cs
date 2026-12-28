using System.Threading.Tasks;

namespace AURA.Agents
{
    public interface IAgent
    {
        string AgentName { get; }
        string Description { get; }
        Task<string> ExecuteTaskAsync(string userCommand);
    }
}
