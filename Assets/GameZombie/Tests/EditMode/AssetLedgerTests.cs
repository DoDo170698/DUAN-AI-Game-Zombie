using System.Collections.Generic;
using System.IO;
using GameZombie.Editor;
using NUnit.Framework;

namespace GameZombie.Tests
{
    public sealed class AssetLedgerTests
    {
        private const string Head = "| ID | Tên | Tác giả | Giấy phép | Bắt buộc ghi công | Cấm phát lại tệp gốc | Dòng ghi công | Tệp trong dự án | AI | Trạng thái |\n|---|---|---|---|---|---|---|---|---|---|\n";
        private const string OwnHead = "\n| Đường dẫn | Script hoặc người tạo | Ngày | AI |\n|---|---|---|---|\n";

        private static string Row(string files, string state = "Được dùng", string restricted = "Không", string ai = "Không", string id = "TPA-001") =>
            $"| {id} | A\\|B | C | MIT | Có | {restricted} | credit | {files} | {ai} | {state} |\n";

        private static List<string> Errors(string rows, string own, params string[] files)
        {
            AssetLedgerAudit.Check(AssetLedger.Parse(Head + rows + OwnHead + own), files, out List<string> errors, out _);
            return errors;
        }

        [Test]
        public void AC36_ListedFilesPass()
        {
            string rows = Row("Assets/A/*.png; Assets/B/**/ZA_*.asset");
            Assert.That(Errors(rows, "| Assets/Own/x.wav | me | 2026 | Không |\n", "Assets/A/x.png", "Assets/B/ZA_1.asset", "Assets/B/c/ZA_2.asset", "Assets/Own/x.wav"), Is.Empty);
        }

        [Test]
        public void AC36_UnlistedFileFails() => Assert.That(Errors(Row("Assets/A/*.png"), "", "Assets/A/deep/x.png"), Has.Count.EqualTo(1));

        [TestCase("Chỉ thử nghiệm")]
        [TestCase("Chờ duyệt")]
        [TestCase("Đã gỡ")]
        public void AC36_WrongStateFails(string state) => Assert.That(Errors(Row("Assets/A/x.png", state), "", "Assets/A/x.png"), Has.Count.EqualTo(1));

        [Test]
        public void AC36_RestrictedFilesStayInTheirFolder()
        {
            string rows = Row("Assets/A/x.png; Assets/GameZombie/Restricted/y.png", restricted: "Có");
            Assert.That(Errors(rows, "", "Assets/A/x.png", "Assets/GameZombie/Restricted/y.png"), Has.Count.EqualTo(1));
        }

        [Test]
        public void AC36_EmptyAiCellFails() => Assert.That(Errors(Row("Assets/A/x.png", ai: ""), "", "Assets/A/x.png"), Has.Count.EqualTo(1));

        [Test]
        public void AC36_RowWithoutFilesOnlyWarns()
        {
            AssetLedgerAudit.Check(AssetLedger.Parse(Head + Row("Assets/Later/x.png") + OwnHead), new string[0], out List<string> errors, out List<string> warnings);
            Assert.That(errors, Is.Empty);
            Assert.That(warnings, Has.Count.EqualTo(1));
        }

        [Test]
        public void AC36_BrokenLedgerFails()
        {
            Assert.That(Errors(Row("") + Row(""), ""), Is.Not.Empty, "the same ID twice");
            Assert.That(Errors("| TPA-001 | too short |\n", ""), Is.Not.Empty);
            Assert.That(AssetLedger.Parse(Head).Errors, Is.Not.Empty, "one table missing");
        }

        [TestCase("Assets/a.png", true)]
        [TestCase("Assets/a.WAV", true)]
        [TestCase("Assets/ZA_Body.asset", true)]
        [TestCase("Assets/M_Wall.mat", false)]
        [TestCase("Assets/a.png.meta", false)]
        public void AC36_KnowsWhatNeedsARow(string path, bool needed) => Assert.That(AssetLedgerAudit.NeedsRow(path), Is.EqualTo(needed));

        [Test]
        public void AC36_ThisProjectPasses()
        {
            AssetLedgerAudit.Check(AssetLedger.Parse(File.ReadAllText(AssetLedgerAudit.LedgerFile)), AssetLedgerAudit.ProjectFiles(), out List<string> errors, out _);
            Assert.That(errors, Is.Empty);
        }
    }
}
