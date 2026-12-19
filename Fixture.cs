using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
class Fixture {
    static void Main(){
        string here=System.Reflection.Assembly.GetExecutingAssembly().Location;
        if(!Path.GetFileName(here).StartsWith("Tg")){Thread.Sleep(30000);return;}
        string input=Environment.GetEnvironmentVariable("PULSE_TEST_PORT");
        if(String.IsNullOrEmpty(input))return;
        var l=new TcpListener(IPAddress.Loopback,Int32.Parse(input));
        l.Start();Thread.Sleep(30000);l.Stop();
    }
}
