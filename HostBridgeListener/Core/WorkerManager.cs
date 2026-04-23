using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HostBridgeListener.Models;
using HostBridgeListener.Helpers;

namespace HostBridgeListener.Core
{
    public class WorkerManager
    {
        private List<Task> workers = new List<Task>();

        public int WorkerCount => workers.Count(t => !t.IsCompleted);

        // Start N worker tasks
        public void StartWorkers(frmMain form, int workerCount)
        {
            for (int i = 0; i < workerCount; i++)
            {
                var task = Task.Run(async () => await WorkerLoop(form));
                workers.Add(task);
            }            
        }

        private async Task WorkerLoop(frmMain form)
        {
            while (MessagePipeline.IsRunning)
            {
                if (MessagePipeline.Queue.TryDequeue(out PosMessage msg))
                {
                    // Update UI
                    form.AddMessage(msg.IP, msg.Port, msg.ISOMessage, msg.CorrelationId);
                    form.IncrementMessagesProcessed();
                    form.UpdateQueueCapacity();

                    string searchKey = Utilities.FindSearchKey(msg.ISOMessage, Utilities.searchKeyMap);

                    if (searchKey != null)                    
                        form.IncrementDiagnosticCount();
                    else                    
                        form.IncrementTransactionCount();

                    await Task.Delay(1); // simulate DB or processing

                    // Call your real processing methods: parse ISO, save DB, generate receipt
                    // Main Process
                    //await PosProcessor.ProcessAsync(msg);
                }
                else
                {  
                    await Task.Delay(1);
                }
            }
        }
    }
}
