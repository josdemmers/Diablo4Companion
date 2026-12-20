using D4Companion.Entities;
using D4Companion.Helpers;
using D4Companion.Interfaces;
using D4Companion.Services;
using FuzzierSharp.SimilarityRatio.Scorer.StrategySensitive;
using FuzzierSharp.SimilarityRatio;
using System.Text.Json;
using FuzzierSharp;
using FuzzierSharp.SimilarityRatio.Scorer.Composite;

namespace D4Companion.Tests
{
    public class FuzzierSharpTests
    {
        // enUS
        private List<AffixInfo> _affixes = new List<AffixInfo>();
        private List<SigilInfo> _sigils = new List<SigilInfo>();
        private List<string> _affixDescriptions = new List<string>();
        private List<string> _sigilNames = new List<string>();
        private Dictionary<string, List<string>> _affixMapDescriptionToId = new Dictionary<string, List<string>>();
        private Dictionary<string, List<string>> _sigilMapNameToId = new Dictionary<string, List<string>>();
        private Dictionary<string, string> _affixTestMappings = new Dictionary<string, string>();
        private Dictionary<string, string> _sigilTestMappings = new Dictionary<string, string>();

        // zhCN
        private List<AffixInfo> _affixeszhCN = new List<AffixInfo>();
        private List<string> _affixDescriptionszhCN = new List<string>();
        private Dictionary<string, List<string>> _affixMapDescriptionToIdzhCN = new Dictionary<string, List<string>>();
        private Dictionary<string, string> _affixTestMappingszhCN = new Dictionary<string, string>();



        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            // Init data
            InitAffixData();
            InitAffixDatazhCN();
            InitSigilData();
            InitTestData();
        }

        [SetUp]
        public void Setup()
        {
        }

        [Test]
        public void DefaultRatioScorerTest()
        {
            // DefaultRatioScorer is currently used for affixes.

            Assert.Multiple(() =>
            {
                foreach (var affixTest in _affixTestMappings)
                {
                    var textFiltered = FilterAffixText(affixTest.Key);
                    var result = Process.ExtractOne(textFiltered, _affixDescriptions, scorer: ScorerCache.Get<DefaultRatioScorer>());
                    var affixIds = _affixMapDescriptionToId[result.Value];

                    Assert.That(affixIds, Does.Contain(affixTest.Value), $"Original Input: {affixTest.Key} {Environment.NewLine}Input: {textFiltered}");
                }

                foreach (var sigilTest in _sigilTestMappings)
                {
                    var result = Process.ExtractOne(sigilTest.Key, _sigilNames, scorer: ScorerCache.Get<DefaultRatioScorer>());
                    var sigilIds = _sigilMapNameToId[result.Value];

                    Assert.That(sigilIds, Does.Contain(sigilTest.Value), $"Input: {sigilTest.Key}");
                }
            });
        }

        [Test]
        public void DefaultRatioScorerTestzhCN()
        {
            Assert.Multiple(() =>
            {
                foreach (var affixTest in _affixTestMappingszhCN)
                {
                    var result = Process.ExtractOne(affixTest.Key, _affixDescriptionszhCN, processor: (s) => s, scorer: ScorerCache.Get<DefaultRatioScorer>());
                    var affixIds = _affixMapDescriptionToIdzhCN[result.Value];

                    Assert.That(affixIds, Does.Contain(affixTest.Value), $"Input: {affixTest.Key}");
                }
            });
        }

        [Test, Explicit("Scorer comparison: the app uses DefaultRatioScorer for affixes.")]
        public void PartialRatioScorerTest()
        {
            Assert.Multiple(() =>
            {
                foreach (var affixTest in _affixTestMappings)
                {
                    var result = Process.ExtractOne(affixTest.Key, _affixDescriptions, scorer: ScorerCache.Get<PartialRatioScorer>());
                    var affixIds = _affixMapDescriptionToId[result.Value];

                    Assert.That(affixIds, Does.Contain(affixTest.Value), $"Input: {affixTest.Key}");
                }

                foreach (var sigilTest in _sigilTestMappings)
                {
                    var result = Process.ExtractOne(sigilTest.Key, _sigilNames, scorer: ScorerCache.Get<PartialRatioScorer>());
                    var sigilIds = _sigilMapNameToId[result.Value];

                    Assert.That(sigilIds, Does.Contain(sigilTest.Value), $"Input: {sigilTest.Key}");
                }
            });
        }

        [Test, Explicit("Scorer comparison: the app uses DefaultRatioScorer for affixes.")]
        public void TokenSetScorerTest()
        {
            Assert.Multiple(() =>
            {
                foreach (var affixTest in _affixTestMappings)
                {
                    var result = Process.ExtractOne(affixTest.Key, _affixDescriptions, scorer: ScorerCache.Get<TokenSetScorer>());
                    var affixIds = _affixMapDescriptionToId[result.Value];

                    Assert.That(affixIds, Does.Contain(affixTest.Value), $"Input: {affixTest.Key}");
                }

                foreach (var sigilTest in _sigilTestMappings)
                {
                    var result = Process.ExtractOne(sigilTest.Key, _sigilNames, scorer: ScorerCache.Get<TokenSetScorer>());
                    var sigilIds = _sigilMapNameToId[result.Value];

                    Assert.That(sigilIds, Does.Contain(sigilTest.Value), $"Input: {sigilTest.Key}");
                }
            });
        }

        [Test, Explicit("Scorer comparison: the app uses DefaultRatioScorer for affixes.")]
        public void PartialTokenSetScorerTest()
        {
            Assert.Multiple(() =>
            {
                foreach (var affixTest in _affixTestMappings)
                {
                    var result = Process.ExtractOne(affixTest.Key, _affixDescriptions, scorer: ScorerCache.Get<PartialTokenSetScorer>());
                    var affixIds = _affixMapDescriptionToId[result.Value];

                    Assert.That(affixIds, Does.Contain(affixTest.Value), $"Input: {affixTest.Key}");
                }

                foreach (var sigilTest in _sigilTestMappings)
                {
                    var result = Process.ExtractOne(sigilTest.Key, _sigilNames, scorer: ScorerCache.Get<PartialTokenSetScorer>());
                    var sigilIds = _sigilMapNameToId[result.Value];

                    Assert.That(sigilIds, Does.Contain(sigilTest.Value), $"Input: {sigilTest.Key}");
                }
            });
        }

        [Test, Explicit("Scorer comparison: the app uses DefaultRatioScorer for affixes.")]
        public void TokenSortScorerTest()
        {
            Assert.Multiple(() =>
            {
                foreach (var affixTest in _affixTestMappings)
                {
                    var result = Process.ExtractOne(affixTest.Key, _affixDescriptions, scorer: ScorerCache.Get<TokenSortScorer>());
                    var affixIds = _affixMapDescriptionToId[result.Value];

                    Assert.That(affixIds, Does.Contain(affixTest.Value), $"Input: {affixTest.Key}");
                }

                foreach (var sigilTest in _sigilTestMappings)
                {
                    var result = Process.ExtractOne(sigilTest.Key, _sigilNames, scorer: ScorerCache.Get<TokenSortScorer>());
                    var sigilIds = _sigilMapNameToId[result.Value];

                    Assert.That(sigilIds, Does.Contain(sigilTest.Value), $"Input: {sigilTest.Key}");
                }
            });
        }

        [Test, Explicit("Scorer comparison: the app uses DefaultRatioScorer for affixes.")]
        public void PartialTokenSortScorerTest()
        {
            Assert.Multiple(() =>
            {
                foreach (var affixTest in _affixTestMappings)
                {
                    var result = Process.ExtractOne(affixTest.Key, _affixDescriptions, scorer: ScorerCache.Get<PartialTokenSortScorer>());
                    var affixIds = _affixMapDescriptionToId[result.Value];

                    Assert.That(affixIds, Does.Contain(affixTest.Value), $"Input: {affixTest.Key}");
                }

                foreach (var sigilTest in _sigilTestMappings)
                {
                    var result = Process.ExtractOne(sigilTest.Key, _sigilNames, scorer: ScorerCache.Get<PartialTokenSortScorer>());
                    var sigilIds = _sigilMapNameToId[result.Value];

                    Assert.That(sigilIds, Does.Contain(sigilTest.Value), $"Input: {sigilTest.Key}");
                }
            });
        }

        [Test, Explicit("Scorer comparison: the app uses DefaultRatioScorer for affixes.")]
        public void TokenAbbreviationScorerTest()
        {
            Assert.Multiple(() =>
            {
                foreach (var affixTest in _affixTestMappings)
                {
                    var result = Process.ExtractOne(affixTest.Key, _affixDescriptions, scorer: ScorerCache.Get<TokenAbbreviationScorer>());
                    var affixIds = _affixMapDescriptionToId[result.Value];

                    Assert.That(affixIds, Does.Contain(affixTest.Value), $"Input: {affixTest.Key}");
                }

                foreach (var sigilTest in _sigilTestMappings)
                {
                    var result = Process.ExtractOne(sigilTest.Key, _sigilNames, scorer: ScorerCache.Get<TokenAbbreviationScorer>());
                    var sigilIds = _sigilMapNameToId[result.Value];

                    Assert.That(sigilIds, Does.Contain(sigilTest.Value), $"Input: {sigilTest.Key}");
                }
            });
        }

        [Test, Explicit("Scorer comparison: the app uses DefaultRatioScorer for affixes.")]
        public void PartialTokenAbbreviationScorerTest()
        {
            Assert.Multiple(() =>
            {
                foreach (var affixTest in _affixTestMappings)
                {
                    var result = Process.ExtractOne(affixTest.Key, _affixDescriptions, scorer: ScorerCache.Get<PartialTokenAbbreviationScorer>());
                    var affixIds = _affixMapDescriptionToId[result.Value];

                    Assert.That(affixIds, Does.Contain(affixTest.Value), $"Input: {affixTest.Key}");
                }

                foreach (var sigilTest in _sigilTestMappings)
                {
                    var result = Process.ExtractOne(sigilTest.Key, _sigilNames, scorer: ScorerCache.Get<PartialTokenAbbreviationScorer>());
                    var sigilIds = _sigilMapNameToId[result.Value];

                    Assert.That(sigilIds, Does.Contain(sigilTest.Value), $"Input: {sigilTest.Key}");
                }
            });
        }

        [Test, Explicit("Scorer comparison: the app uses DefaultRatioScorer for affixes.")]
        public void WeightedRatioScorerTest()
        {
            Assert.Multiple(() =>
            {
                foreach (var affixTest in _affixTestMappings)
                {
                    var result = Process.ExtractOne(affixTest.Key, _affixDescriptions, scorer: ScorerCache.Get<WeightedRatioScorer>());
                    var affixIds = _affixMapDescriptionToId[result.Value];

                    Assert.That(affixIds, Does.Contain(affixTest.Value), $"Input: {affixTest.Key}");
                }

                foreach (var sigilTest in _sigilTestMappings)
                {
                    var result = Process.ExtractOne(sigilTest.Key, _sigilNames, scorer: ScorerCache.Get<WeightedRatioScorer>());
                    var sigilIds = _sigilMapNameToId[result.Value];

                    Assert.That(sigilIds, Does.Contain(sigilTest.Value), $"Input: {sigilTest.Key}");
                }
            });
        }

        /// <summary>
        /// Removes numbers, brackets and symbols from tooltip text, as done before matching affixes.
        /// </summary>
        private static string FilterAffixText(string text)
        {
            return String.Concat(text.Where(c =>
                (c < '0' || c > '9') &&
                (c != '[') &&
                (c != ']') &&
                (c != '(') &&
                (c != ')') &&
                (c != '+') &&
                (c != '-') &&
                (c != '.') &&
                (c != ',') &&
                (c != '%')
                )).Trim();
        }

        private void InitAffixData()
        {
            _affixes.Clear();
            string resourcePath = @$".\Data\Affixes.enUS.json";
            using (FileStream? stream = File.OpenRead(resourcePath))
            {
                if (stream != null)
                {
                    // create the options
                    var options = new JsonSerializerOptions()
                    {
                        WriteIndented = true
                    };
                    // register the converter
                    options.Converters.Add(new BoolConverter());
                    options.Converters.Add(new IntConverter());

                    _affixes = JsonSerializer.Deserialize<List<AffixInfo>>(stream, options) ?? new List<AffixInfo>();
                }
            }

            // Create affix description list for FuzzierSharp
            _affixDescriptions.Clear();
            _affixDescriptions = _affixes.Select(affix => affix.DescriptionClean).ToList();

            // Create dictionary to map affix description with affix id
            _affixMapDescriptionToId.Clear();
            _affixMapDescriptionToId = _affixes.ToDictionary(affix => affix.DescriptionClean, affix => affix.IdNameList);
        }

        private void InitAffixDatazhCN()
        {
            _affixeszhCN.Clear();
            string resourcePath = @$".\Data\Affixes.zhCN.json";
            using (FileStream? stream = File.OpenRead(resourcePath))
            {
                if (stream != null)
                {
                    // create the options
                    var options = new JsonSerializerOptions()
                    {
                        WriteIndented = true
                    };
                    // register the converter
                    options.Converters.Add(new BoolConverter());
                    options.Converters.Add(new IntConverter());

                    _affixeszhCN = JsonSerializer.Deserialize<List<AffixInfo>>(stream, options) ?? new List<AffixInfo>();
                }
            }

            // Create affix description list for FuzzierSharp
            _affixDescriptionszhCN.Clear();
            _affixDescriptionszhCN = _affixeszhCN.Select(affix => affix.DescriptionClean).ToList();

            // Create dictionary to map affix description with affix id
            _affixMapDescriptionToIdzhCN.Clear();
            _affixMapDescriptionToIdzhCN = _affixeszhCN.ToDictionary(affix => affix.DescriptionClean, affix => affix.IdNameList);
        }

        private void InitSigilData()
        {
            _sigils.Clear();
            string resourcePath = @$".\Data\Sigils.enUS.json";
            using (FileStream? stream = File.OpenRead(resourcePath))
            {
                if (stream != null)
                {
                    // create the options
                    var options = new JsonSerializerOptions()
                    {
                        WriteIndented = true
                    };
                    // register the converter
                    options.Converters.Add(new BoolConverter());
                    options.Converters.Add(new IntConverter());

                    _sigils = JsonSerializer.Deserialize<List<SigilInfo>>(stream, options) ?? new List<SigilInfo>();
                }
            }

            // Create affix description list for FuzzierSharp
            _sigilNames.Clear();
            _sigilNames = _sigils.Select(affix => affix.Name).ToList();

            // Create dictionary to map affix description with affix id
            _sigilMapNameToId.Clear();
            _sigilMapNameToId = _sigils.ToDictionary(sigil => sigil.Name, sigil => sigil.IdNameList);
        }

        private void InitTestData()
        {
            InitTestDataenUS();
            InitTestDatazhCN();
        }

        private void InitTestDataenUS()
        {
            // Key: Input text, Value: expected affix id
            _affixTestMappings = new Dictionary<string, string>
            {
                {"+715 Thorns","Tempered_Generic_Thorns_Tier3"},
                {"+715 Thoms","Tempered_Generic_Thorns_Tier3"},
                {"18 All Stats","S04_CoreStats_All"},
                {"+10% Damage","Tempered_Damage_Generic_All_Tier3"},
                {"+19.5% Corrupting Damage","Tempered_Damage_Necro_DoT_Shadow_Tier3"},
                {"+19.5% Burning Damage", "Tempered_Damage_Sorc_DoT_Burn_Tier3"},
                {"4.5% Damage Reduction [3.1 - 7.6]%","S04_DamageReduction"},
                {"+3 to Bone Spirit [2-3] (Necromancer Only)","S04_SkillRankBonus_Necro_Special_BoneSpirit" }, // Advanced itemtooltip information
                {"+1,380 Armor [1,350 - 1,500] (+1,380)","S04_Armor" } // Advanced itemtooltip information
            };
            _sigilTestMappings = new Dictionary<string, string>
            {
                {"monster cold resist","DungeonAffix_Minor_Monster_LessCold"}
            };
        }

        private void InitTestDatazhCN()
        {
            // Key: Input text, Value: expected affix id
            _affixTestMappingszhCN = new Dictionary<string, string>
            {
                {"# 点全属性","S04_CoreStats_All"},
                {"+79 点智力","S04_CoreStat_Intelligence"},
                {"幸运一击：最多有 +#% 几率冻结，持续 2 秒","Tempered_Generic_LuckyHit_Freeze_Tier3"},
            };
        }
    }
}