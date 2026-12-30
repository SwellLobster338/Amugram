$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/NetworkService.cs'))
$begin=$source.IndexOf('        private void Update(ConnectionProfile profile)')
$end=$source.IndexOf('        private NetworkType _type',$begin)
$methods=$source.Substring($begin,$end-$begin)
$stub=@'
using System;using System.Linq;using System.Collections.Generic;
public enum NetworkConnectivityLevel{None,LocalAccess,ConstrainedInternetAccess,InternetAccess}
public class Cost{public bool Roaming;}
public class ConnectionProfile{public NetworkConnectivityLevel Level=NetworkConnectivityLevel.InternetAccess;public bool IsWlanConnectionProfile,IsWwanConnectionProfile;public Cost Cost=new Cost();public NetworkConnectivityLevel GetNetworkConnectivityLevel()=>Level;public Cost GetConnectionCost()=>Cost;}
public static class NetworkInformation{public static ConnectionProfile[] Profiles=new ConnectionProfile[0];public static IEnumerable<ConnectionProfile> GetConnectionProfiles()=>Profiles;}
public class NetworkType{}public class NetworkTypeNone:NetworkType{}public class NetworkTypeWiFi:NetworkType{}public class NetworkTypeMobile:NetworkType{}public class NetworkTypeMobileRoaming:NetworkType{}
public class SetNetworkType{public NetworkType Value;public SetNetworkType(NetworkType value){Value=value;}}
public class Proto{public NetworkType Last;public void Send(SetNetworkType n){Last=n.Value;}}
public class NetworkProbe{private Proto _protoService=new Proto();private NetworkType _type;
'@
$test=@'
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 public static void Run(){
  var p=new NetworkProbe();p.Update(null);Check(p._type is NetworkTypeNone,"No interface treated as online");
  var wifi=new ConnectionProfile{IsWlanConnectionProfile=true,Level=NetworkConnectivityLevel.LocalAccess};NetworkInformation.Profiles=new[]{new ConnectionProfile{Level=NetworkConnectivityLevel.None},wifi};p.Update(null);Check(p._type is NetworkTypeWiFi,"NCSI false negative disabled usable Wi-Fi/proxy");
  p.Update(wifi);Check(p._type is NetworkTypeWiFi,"LocalAccess disabled proxy");
  var mobile=new ConnectionProfile{IsWwanConnectionProfile=true,Level=NetworkConnectivityLevel.ConstrainedInternetAccess};p.Update(mobile);Check(p._type is NetworkTypeMobile,"Mobile link misclassified");
  mobile.Cost.Roaming=true;p.Update(mobile);Check(p._type is NetworkTypeMobileRoaming,"Roaming lost");
  p.Update(new ConnectionProfile{Level=NetworkConnectivityLevel.None});Check(p._type is NetworkTypeNone&&p._protoService.Last is NetworkTypeNone,"Disconnected link not sent to TDLib");
 }
}
'@
Add-Type -TypeDefinition ($stub+$methods+$test)
[NetworkProbe]::Run()
'PASS: actual network classification distinguishes no interface/disconnection from NCSI LocalAccess and retains Wi-Fi, mobile and roaming routes.'
