using System.IO;
using System.Threading.Tasks;

namespace PunchKioskMobile.Services
{
    public interface IFileService
    {
        Task<string> SaveImageAsync(Stream stream, string fileName);
    }
}
