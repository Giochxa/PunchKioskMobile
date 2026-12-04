using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace PunchKioskMobile.Services;

public interface IBackgroundTaskService
{
    void StartPeriodicSync(TimeSpan interval, Func<Task> syncAction);
    void StopAll();
}
