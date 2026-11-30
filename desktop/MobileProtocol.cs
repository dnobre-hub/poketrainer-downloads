using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace G_Pokefarm;

internal sealed record MobilePacket(int v,long seq,string iv,string ct);
internal static class MobileProtocol
{
    internal static string Token()=>Base64(RandomNumberGenerator.GetBytes(32));
    internal static string Id()=>Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
    internal static string Base64(byte[] value)=>Convert.ToBase64String(value).TrimEnd('=').Replace('+','-').Replace('/','_');
    internal static byte[] Bytes(string value)=>Convert.FromBase64String(value.Replace('-','+').Replace('_','/').PadRight((value.Length+3)/4*4,'='));
    internal static string Hash(string value)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    internal static byte[] Key(string seed,string room)=>HKDF.DeriveKey(HashAlgorithmName.SHA256,Bytes(seed),32,SHA256.HashData(Encoding.UTF8.GetBytes(room)),Encoding.UTF8.GetBytes("PokeTrainer mobile v1"));
    private static byte[] Aad(string room,string direction,long seq)=>Encoding.UTF8.GetBytes($"PokeTrainer|1|{room}|{direction}|{seq}");
    internal static MobilePacket Seal(byte[] key,string room,string direction,long seq,object value)
    {
        if(seq<1||seq>9007199254740991L)throw new CryptographicException("Sequência inválida.");
        byte[] plain=JsonSerializer.SerializeToUtf8Bytes(value),iv=RandomNumberGenerator.GetBytes(12),ct=new byte[plain.Length],tag=new byte[16];
        using var aes=new AesGcm(key,16);aes.Encrypt(iv,plain,ct,tag,Aad(room,direction,seq));
        return new(1,seq,Base64(iv),Base64(ct.Concat(tag).ToArray()));
    }
    internal static JsonElement Open(byte[] key,string room,string direction,MobilePacket packet)
    {
        if(packet.v!=1||packet.seq<1||packet.seq>9007199254740991L||packet.ct.Length>18000)throw new CryptographicException("Pacote inválido.");
        byte[] iv=Bytes(packet.iv),ct=Bytes(packet.ct);if(iv.Length!=12||ct.Length<16)throw new CryptographicException("Pacote inválido.");
        byte[] plain=new byte[ct.Length-16];using var aes=new AesGcm(key,16);aes.Decrypt(iv,ct.AsSpan(0,ct.Length-16),ct.AsSpan(ct.Length-16),plain,Aad(room,direction,packet.seq));
        using var json=JsonDocument.Parse(plain);return json.RootElement.Clone();
    }
}
