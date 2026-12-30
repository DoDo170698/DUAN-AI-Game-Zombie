using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using GameZombie.Net;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>The ciphers against the test vectors of the documents they come from.</summary>
    public sealed class CryptoTests
    {
        internal static byte[] Hex(string text)
        {
            text = new string(text.Where(Uri.IsHexDigit).ToArray());
            return Enumerable.Range(0, text.Length / 2).Select(i => Convert.ToByte(text.Substring(2 * i, 2), 16)).ToArray();
        }

        private static byte[] Text(string text) => Encoding.ASCII.GetBytes(text);
        private static byte[] Count(int from, int length) => Enumerable.Range(from, length).Select(i => (byte)i).ToArray();

        // RFC 7748 --------------------------------------------------------------------------------

        [TestCase("a546e36bf0527c9d3b16154b82465edd62144c0ac1fc5a18506a2244ba449ac4", "e6db6867583030db3594c1a424b15f7c726624ec26b3353b10a903a6d0ab1c4c", "c3da55379de9c6908e94ea4df28d084f32eccf03491c71f754b4075577a28552")]
        [TestCase("4b66e9d4d1b4673c5ad22691957d6af5c11b6421e0ea01d42ca4169e7918ba0d", "e5210f12786811d3f4b7959d0538ae2c31dbe7106fc03c3efc4cd549c715a493", "95cbde9476e8907d7aade45cb4b873f88b595a68799fa152e6f8f7647aac7957")]
        public void X25519_MultipliesAsInTheRfc(string scalar, string point, string expected) =>
            Assert.That(X25519.Multiply(Hex(scalar), Hex(point)), Is.EqualTo(Hex(expected)));

        [TestCase(1, "422c8e7a6227d7bca1350b3e2bb7279f7897b87bb6854b783c60e80311ae3079")]
        [TestCase(1000, "684cf59ba83309552800ef566f2f4d3c1c3887c49360e3875f2eb94d99532c51")]
        public void X25519_AgainAndAgain(int times, string expected)
        {
            byte[] k = Hex("0900000000000000000000000000000000000000000000000000000000000000"), u = k;
            for (int i = 0; i < times; i++) (k, u) = (X25519.Multiply(k, u), k);
            Assert.That(k, Is.EqualTo(Hex(expected)));
        }

        [Test]
        public void X25519_BothSidesAgree()
        {
            byte[] alice = Hex("77076d0a7318a57d3c16c17251b26645df4c2f87ebc0992ab177fba51db92c2a"), bob = Hex("5dab087e624a8a4b79e17f8b83800ee66f3bb1292618b6fd1c2f8b27ff88e0eb");
            byte[] fromAlice = X25519.PublicKey(alice), fromBob = X25519.PublicKey(bob), secret = Hex("4a5d9d5ba4ce2de1728e3bf480350f25e07e21c947d19e3376f09b3c1e161742");
            Assert.That(fromAlice, Is.EqualTo(Hex("8520f0098930a754748b7ddcb43ef75a0dbf3a0d26381af4eba4a98eaa9b4e6a")));
            Assert.That(fromBob, Is.EqualTo(Hex("de9edb7d7b7dc1b4d35b61c2ece435373f8343c85b78674dadfc7e146f882b4f")));
            Assert.That(X25519.Agree(alice, fromBob), Is.EqualTo(secret));
            Assert.That(X25519.Agree(bob, fromAlice), Is.EqualTo(secret));
            for (int i = 0; i < 20; i++)
            {
                byte[] one = X25519.NewPrivateKey(), other = X25519.NewPrivateKey();
                Assert.That(one, Is.Not.EqualTo(other));
                Assert.That(X25519.Agree(one, X25519.PublicKey(other)), Is.EqualTo(X25519.Agree(other, X25519.PublicKey(one))));
            }
        }

        /// <summary>Points of a small order lead everybody to the same number.</summary>
        [TestCase("0000000000000000000000000000000000000000000000000000000000000000")]
        [TestCase("0100000000000000000000000000000000000000000000000000000000000000")]
        [TestCase("e0eb7a7c3b41b8ae1656e3faf19fc46ada098deb9c32b1fd866205165f49b800")]
        [TestCase("ecffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff7f")]
        [TestCase("edffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff7f")]
        public void X25519_RefusesPointsThatGiveNothingAway(string point) =>
            Assert.That(X25519.Agree(X25519.NewPrivateKey(), Hex(point)), Is.Null);

        // RFC 8439 --------------------------------------------------------------------------------

        private const string SunscreenText = "Ladies and Gentlemen of the class of '99: If I could offer you only one tip for the future, sunscreen would be it.";
        private const string SunscreenSealed =
            "d3 1a 8d 34 64 8e 60 db 7b 86 af bc 53 ef 7e c2 a4 ad ed 51 29 6e 08 fe a9 e2 b5 a7 36 ee 62 d6 3d be a4 5e 8c a9 67 12 82 fa fb 69 da 92 72 8b" +
            "1a 71 de 0a 9e 06 0b 29 05 d6 a5 b6 7e cd 3b 36 92 dd bd 7f 2d 77 8b 8c 98 03 ae e3 28 09 1b 58 fa b3 24 e4 fa d6 75 94 55 85 80 8b 48 31 d7 bc" +
            "3f f4 de f0 8e 4b 7a 9d e5 76 d2 65 86 ce c6 4b 61 16";

        [Test]
        public void ChaChaPoly_SealsAsInTheRfc()
        {
            var cipher = new ChaChaPoly(Count(0x80, 32));
            byte[] nonce = Hex("07 00 00 00 40 41 42 43 44 45 46 47"), known = Hex("50 51 52 53 c0 c1 c2 c3 c4 c5 c6 c7"), text = Text(SunscreenText), tag = new byte[16];
            cipher.Seal(nonce, known, text, tag);
            Assert.That(text, Is.EqualTo(Hex(SunscreenSealed)));
            Assert.That(tag, Is.EqualTo(Hex("1a e1 0b 59 4f 09 e2 6a 7e 90 2e cb d0 60 06 91")));
            Assert.That(cipher.Open(nonce, known, text, tag), Is.True);
            Assert.That(text, Is.EqualTo(Text(SunscreenText)));
        }

        [Test]
        public void ChaChaPoly_OpensAsInTheRfc()
        {
            var cipher = new ChaChaPoly(Hex("1c 92 40 a5 eb 55 d3 8a f3 33 88 86 04 f6 b5 f0 47 39 17 c1 40 2b 80 09 9d ca 5c bc 20 70 75 c0"));
            byte[] text = Hex(
                "64 a0 86 15 75 86 1a f4 60 f0 62 c7 9b e6 43 bd 5e 80 5c fd 34 5c f3 89 f1 08 67 0a c7 6c 8c b2 4c 6c fc 18 75 5d 43 ee a0 9e e9 4e 38 2d 26 b0" +
                "bd b7 b7 3c 32 1b 01 00 d4 f0 3b 7f 35 58 94 cf 33 2f 83 0e 71 0b 97 ce 98 c8 a8 4a bd 0b 94 81 14 ad 17 6e 00 8d 33 bd 60 f9 82 b1 ff 37 c8 55" +
                "97 97 a0 6e f4 f0 ef 61 c1 86 32 4e 2b 35 06 38 36 06 90 7b 6a 7c 02 b0 f9 f6 15 7b 53 c8 67 e4 b9 16 6c 76 7b 80 4d 46 a5 9b 52 16 cd e7 a4 e9" +
                "90 40 c5 a4 04 33 22 5e e2 82 a1 b0 a0 6c 52 3e af 45 34 d7 f8 3f a1 15 5b 00 47 71 8c bc 54 6a 0d 07 2b 04 b3 56 4e ea 1b 42 22 73 f5 48 27 1a" +
                "0b b2 31 60 53 fa 76 99 19 55 eb d6 31 59 43 4e ce bb 4e 46 6d ae 5a 10 73 a6 72 76 27 09 7a 10 49 e6 17 d9 1d 36 10 94 fa 68 f0 ff 77 98 71 30" +
                "30 5b ea ba 2e da 04 df 99 7b 71 4d 6c 6f 2c 29 a6 ad 5c b4 02 2b 02 70 9b");
            Assert.That(cipher.Open(Hex("00 00 00 00 01 02 03 04 05 06 07 08"), Hex("f3 33 88 86 00 00 00 00 00 00 4e 91"), text, Hex("ee ad 9d 67 89 0c bb 22 39 23 36 fe a1 85 1f 38")), Is.True);
            Assert.That(Encoding.UTF8.GetString(text), Is.EqualTo("Internet-Drafts are draft documents valid for a maximum of six months and may be updated, replaced, or obsoleted by other documents at any time. " +
                "It is inappropriate to use Internet-Drafts as reference material or to cite them other than as /\u201cwork in progress./\u201d"));
        }

        /// <summary>The numbers at the edges, where a carry is easily lost: vectors 7 to 11 of appendix A.3.</summary>
        [TestCase("01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", "FF FF FF FF FF FF FF FF FF FF FF FF FF FF FF FF F0 FF FF FF FF FF FF FF FF FF FF FF FF FF FF FF 11 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", "05 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00")]
        [TestCase("01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", "FF FF FF FF FF FF FF FF FF FF FF FF FF FF FF FF FB FE FE FE FE FE FE FE FE FE FE FE FE FE FE FE 01 01 01 01 01 01 01 01 01 01 01 01 01 01 01 01", "00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00")]
        [TestCase("02 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", "FD FF FF FF FF FF FF FF FF FF FF FF FF FF FF FF", "FA FF FF FF FF FF FF FF FF FF FF FF FF FF FF FF")]
        [TestCase("01 00 00 00 00 00 00 00 04 00 00 00 00 00 00 00", "E3 35 94 D7 50 5E 43 B9 00 00 00 00 00 00 00 00 33 94 D7 50 5E 43 79 CD 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", "14 00 00 00 00 00 00 00 55 00 00 00 00 00 00 00")]
        [TestCase("01 00 00 00 00 00 00 00 04 00 00 00 00 00 00 00", "E3 35 94 D7 50 5E 43 B9 00 00 00 00 00 00 00 00 33 94 D7 50 5E 43 79 CD 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", "13 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00")]
        public void Poly1305_KeepsEveryCarry(string r, string message, string tag) =>
            Assert.That(ChaChaPoly.Poly1305(Hex(r).Concat(new byte[16]).ToArray(), Hex(message)), Is.EqualTo(Hex(tag)));

        [Test]
        public void ChaChaPoly_NoticesEveryChange()
        {
            var cipher = new ChaChaPoly(Count(1, 32));
            for (int length = 0; length < 200; length += 7)
            {
                byte[] known = { 3, 1, 2, 3, 4 }, text = Count(5, length), tag = new byte[16];
                cipher.Seal(77ul, known, text, tag);
                byte[] kept = (byte[])text.Clone();
                Assert.That(cipher.Open(78ul, known, text, tag), Is.False, "another count");
                known[1] ^= 1;
                Assert.That(cipher.Open(77ul, known, text, tag), Is.False, "another header");
                known[1] ^= 1;
                tag[15] ^= 128;
                Assert.That(cipher.Open(77ul, known, text, tag), Is.False, "another tag");
                tag[15] ^= 128;
                if (length > 0)
                {
                    text[length / 2] ^= 4;
                    Assert.That(cipher.Open(77ul, known, text, tag), Is.False, "another text");
                    text[length / 2] ^= 4;
                }
                Assert.That(text, Is.EqualTo(kept), "A refused text is left alone.");
                Assert.That(cipher.Open(77ul, known, text, tag), Is.True);
                Assert.That(text, Is.EqualTo(Count(5, length)));
            }
        }

        // RFC 5869, RFC 7914 -----------------------------------------------------------------------

        [TestCase("0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b", "000102030405060708090a0b0c", "f0f1f2f3f4f5f6f7f8f9", "077709362c2e32df0ddc3f0dc47bba6390b6c73bb50f9c3122ec844ad7c2b3e5",
            "3cb25f25faacd57a90434f64d0362f2a2d2d0a90cf1a5a4c5db02d56ecc4c5bf34007208d5b887185865")]
        [TestCase("000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f202122232425262728292a2b2c2d2e2f303132333435363738393a3b3c3d3e3f404142434445464748494a4b4c4d4e4f",
            "606162636465666768696a6b6c6d6e6f707172737475767778797a7b7c7d7e7f808182838485868788898a8b8c8d8e8f909192939495969798999a9b9c9d9e9fa0a1a2a3a4a5a6a7a8a9aaabacadaeaf",
            "b0b1b2b3b4b5b6b7b8b9babbbcbdbebfc0c1c2c3c4c5c6c7c8c9cacbcccdcecfd0d1d2d3d4d5d6d7d8d9dadbdcdddedfe0e1e2e3e4e5e6e7e8e9eaebecedeeeff0f1f2f3f4f5f6f7f8f9fafbfcfdfeff",
            "06a6b88c5853361a06104c9ceb35b45cef760014904671014a193f40c15fc244",
            "b11e398dc80327a1c8e7f78c596a49344f012eda2d4efad8a050cc4c19afa97c59045a99cac7827271cb41c65e590e09da3275600c2f09b8367793a9aca3db71cc30c58179ec3e87c14c01d5c1f3434f1d87")]
        [TestCase("0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b0b", "", "", "19ef24a32c717b167f33a91d6f648bdf96596776afdb6377ac434c1c293ccb04", "8da4e775a563c18f715f802a063c5a31b8a11f5c5ee1879ec3454e5f3c738d2d9d201395faa4b61a96c8")]
        public void Hkdf_MakesTheKeysOfTheRfc(string secret, string salt, string info, string even, string expected)
        {
            byte[] key = Sha256.Extract(Hex(salt), Hex(secret));
            Assert.That(key, Is.EqualTo(Hex(even)));
            Assert.That(Sha256.Expand(key, Hex(info), expected.Length / 2), Is.EqualTo(Hex(expected)));
        }

        [TestCase("passwd", "salt", 1, "55 ac 04 6e 56 e3 08 9f ec 16 91 c2 25 44 b6 05 f9 41 85 21 6d de 04 65 e6 8b 9d 57 c2 0d ac bc")]
        [TestCase("Password", "NaCl", 80000, "4d dc d8 f6 0b 98 be 21 83 0c ee 5e f2 27 01 f9 64 1a 44 18 d0 4c 04 14 ae ff 08 87 6b 34 ab 56")]
        public void Pbkdf2_MakesTheKeyOfTheRfc(string secret, string salt, int rounds, string expected) =>
            Assert.That(Sha256.Slow(Text(secret), Text(salt), rounds), Is.EqualTo(Hex(expected)));

        /// <summary>Against the system, for every length around the edges of a block.</summary>
        [Test]
        public void Sha256_IsTheOneOfTheSystem()
        {
            using (var system = SHA256.Create())
                for (int length = 0; length < 200; length++)
                {
                    byte[] text = Count(length, length);
                    Assert.That(Sha256.Hash(text), Is.EqualTo(system.ComputeHash(text)), length + " bytes");
                    Assert.That(Sha256.Hash(Count(length, length / 3), Count(length + length / 3, length - length / 3)), Is.EqualTo(Sha256.Hash(text)), "in two parts");
                    using (var mac = new HMACSHA256(text)) Assert.That(Sha256.Mac(text, Text("abc")), Is.EqualTo(mac.ComputeHash(Text("abc"))), "HMAC with a key of " + length);
                }
        }
    }
}
