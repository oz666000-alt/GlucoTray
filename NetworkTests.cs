using System;
using System.Net;
namespace GlucoTray {
 internal static class NetworkTests {
  private static void Check(bool value) { if (!value) throw new Exception("Network regression test failed"); }
  public static int Main() {
   int calls=0, delays=0;
   Check(NetworkRequest.Execute(delegate { calls++; return 42; }, delegate { delays++; })==42 && calls==1 && delays==0);
   calls=0;
   Check(NetworkRequest.Execute(delegate { if (++calls==1) throw new WebException("PRIVATE", WebExceptionStatus.NameResolutionFailure); return 42; }, delegate { delays++; })==42 && calls==2 && delays==1);
   foreach (WebExceptionStatus status in new[] { WebExceptionStatus.NameResolutionFailure, WebExceptionStatus.ProxyNameResolutionFailure, WebExceptionStatus.Timeout, WebExceptionStatus.ConnectFailure, WebExceptionStatus.TrustFailure, WebExceptionStatus.SecureChannelFailure }) {
    calls=0; delays=0;
    try { NetworkRequest.Execute<int>(delegate { calls++; throw new WebException("PRIVATE",status); },delegate { delays++; }); throw new Exception("Expected failure"); }
    catch(Exception ex) { Check(!ex.Message.Contains("PRIVATE") && ex.Message.Contains(status.ToString())); }
    bool dns=status==WebExceptionStatus.NameResolutionFailure || status==WebExceptionStatus.ProxyNameResolutionFailure;
    Check(calls==(dns?2:1) && delays==(dns?1:0));
   }
   calls=0;
   try { NetworkRequest.Execute<int>(delegate { calls++; throw new InvalidOperationException("Non-network"); }, delegate { throw new Exception("Should not retry"); }); }
   catch(InvalidOperationException) { Check(calls==1); }
   Console.WriteLine("NETWORK_TESTS_OK: success, transient DNS, persistent DNS, proxy DNS, timeout, connection, TLS, no secret leakage, bounded retry");
   return 0;
  }
 }
}
