// 本文件由 GPT-5 新增：文件归类名称识别回归测试

#region 由 GPT-5 新增：文件归类名称识别回归测试
using CustomTools;

namespace TestProject
{
    [TestClass]
    public sealed class RegexsTest
    {
        [TestMethod]
        [DataRow("[itaco＠お仕事募集中です]")]
        [DataRow("[NandZ＠Skeb募集中]")]
        [DataRow("[velikᴧin]")]
        [DataRow("[プリプリＪＥＴ＠新委託中！]")]
        [DataRow("[라란티스]")]
        public void 名称表达式应识别多语言标签(string expected)
        {
            var matches = Regexs.Fixexp.Matches(expected);

            Assert.AreEqual(1, matches.Count);
            Assert.AreEqual(expected, matches[0].Value);
        }

        [TestMethod]
        public void 名称表达式应分别提取连续标签()
        {
            var matches = Regexs.Fixexp
                .Matches("[velikᴧin][プリプリＪＥＴ＠新委託中！]")
                .Select(match => match.Value)
                .ToArray();

            CollectionAssert.AreEqual(
                new[] { "[velikᴧin]", "[プリプリＪＥＴ＠新委託中！]" },
                matches);
        }
    }
}
#endregion
