using System.Data;
using PlasticGui.WorkspaceWindow;
using PlasticPipe.PlasticProtocol.Messages;

namespace MergeTown.Config
{
    public sealed class ItemConfig
    {
        public int Id{get;set;}
        public int Level{get;set;}
        public int NextId{get;set;}
        public int NextCount{get;set;}
    }
}