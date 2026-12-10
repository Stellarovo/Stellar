using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;



// 文件职责：加密与摘要工具：使用 AES 对文本进行加解密，并提供 SHA-256 摘要计算能力。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Utility
{
    
    // 类型说明：轻量加密工具类；first/last 作为当前 AES 实现使用的密钥与 IV 字节来源。
    public class Crypto
    {
        private string first = "1";
        private string last = "1";

        
        
        // 代码作用：使用当前 AES 密钥和 IV 将字符串写入加密流，返回最终密文字节数组。
        // 软件位置：该成员归属「加密与摘要工具：使用 AES 对文本进行加解密，并提供 SHA-256 摘要计算能力。」组件，是该组件在软件运行流程中的具体实现。
        public byte[] Encrypt(string content)
        {
            using var aesAlg = Aes.Create();
            using var encryptor = aesAlg.CreateEncryptor(first.ToBytes(), last.ToBytes());
            using var msEncrypt = new MemoryStream();
            using var csEncrypt = new CryptoStream(msEncrypt, encryptor, CryptoStreamMode.Write);
            using (StreamWriter swEncrypt = new StreamWriter(csEncrypt))
            {
                swEncrypt.Write(content);
            }
            return msEncrypt.ToArray();
        }

        
        
        // 代码作用：使用与 Encrypt 相同的 AES 参数解密字节数组，并读取解密后的完整文本。
        // 软件位置：该成员归属「加密与摘要工具：使用 AES 对文本进行加解密，并提供 SHA-256 摘要计算能力。」组件，是该组件在软件运行流程中的具体实现。
        public string Decrypt(byte[] bytes)
        {
            using var aesAlg = Aes.Create();
            using var decryptor = aesAlg.CreateDecryptor(first.ToBytes(), last.ToBytes());
            using var msDecrypt = new MemoryStream(bytes);
            using var csDecrypt = new CryptoStream(msDecrypt, decryptor, CryptoStreamMode.Read);
            using var srDecrypt = new StreamReader(csDecrypt);
            return srDecrypt.ReadToEnd();
        }

        
        
        // 代码作用：使用 SHA-256 对 UTF-8 编码的输入字符串计算摘要，返回固定长度的哈希字节。
        // 软件位置：该成员归属「加密与摘要工具：使用 AES 对文本进行加解密，并提供 SHA-256 摘要计算能力。」组件，是该组件在软件运行流程中的具体实现。
        public byte[] GetHash(string inputString)
        {
            using var algorithm = SHA256.Create();
            return algorithm.ComputeHash(Encoding.UTF8.GetBytes(inputString));
        }
    }
}
