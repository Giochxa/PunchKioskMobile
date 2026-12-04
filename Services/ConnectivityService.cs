using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Maui.Networking;

namespace PunchKioskMobile.Services;

public class ConnectivityService : IConnectivityService
{
    public bool IsConnected
    {
        get
        {
            var access = Connectivity.NetworkAccess;

            // Treat pure LAN & limited internet as "connected" for our server
            return access == NetworkAccess.Internet
                || access == NetworkAccess.Local
                || access == NetworkAccess.ConstrainedInternet;
        }
    }

    public event EventHandler<bool>? ConnectivityChanged;

    public ConnectivityService()
    {
        Connectivity.ConnectivityChanged += (s, e) =>
        {
            bool connected =
                e.NetworkAccess == NetworkAccess.Internet
                || e.NetworkAccess == NetworkAccess.Local
                || e.NetworkAccess == NetworkAccess.ConstrainedInternet;

            ConnectivityChanged?.Invoke(this, connected);
        };
    }
}
