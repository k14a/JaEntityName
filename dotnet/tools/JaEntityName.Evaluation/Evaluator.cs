using System.Text;

namespace JaEntityName.Evaluation;

/// <summary>1法人の正規化の結果。</summary>
internal sealed record EvaluatedEntity(
    HoujinRecord Record,
    string Text,
    string Notation,
    EntityName Result);

/// <summary>全件に正規化をかけ、集計する。</summary>
internal sealed class Evaluator {
    // 法人種別コードと、その法人種別で付いているはずの法人格
    public static readonly IReadOnlyDictionary<string, string> KindNames = new Dictionary<string, string> {
        ["101"] = "国の機関",
        ["201"] = "地方公共団体",
        ["301"] = "株式会社",
        ["302"] = "有限会社",
        ["303"] = "合名会社",
        ["304"] = "合資会社",
        ["305"] = "合同会社",
        ["399"] = "その他の設立登記法人",
        ["401"] = "外国会社等",
        ["499"] = "その他",
    };

    public static readonly IReadOnlyDictionary<string, string> ExpectedCorporateTypes = new Dictionary<string, string> {
        ["301"] = "株式会社",
        ["302"] = "有限会社",
        ["303"] = "合名会社",
        ["304"] = "合資会社",
        ["305"] = "合同会社",
    };

    public List<EvaluatedEntity> Entities { get; } = [];

    public int DuplicateNumbers { get; private set; }

    public void Load(IEnumerable<HoujinRecord> records, Action<int>? progress = null) {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in records) {
            if (!seen.Add(record.CorporateNumber)) {
                this.DuplicateNumbers++;
            }

            var result = EntityNameNormalizer.Normalize(record.Name);
            var text = Prepare(record.Name);
            // 切り離した支店名は、法人格の表記に含めない（支店名との間に区切りの記号が残ることがある）
            var head = result.BranchName is null ? text : text[..(text.Length - result.BranchName.Length)];
            var notation = result.Position switch {
                CorporateTypePosition.Prefix => head[..(head.Length - result.CoreName.Length)],
                CorporateTypePosition.Suffix => head[result.CoreName.Length..],
                _ => string.Empty,
            };
            this.Entities.Add(new EvaluatedEntity(record, text, notation, result));
            if (this.Entities.Count % 500_000 == 0) {
                progress?.Invoke(this.Entities.Count);
            }
        }
    }

    // EntityNameNormalizer が法人格を探す前の形（NFKC、空白の除去、NFC）。取り出した表記を求めるのに使う
    public static string Prepare(string name) {
        var nfkc = name.Normalize(NormalizationForm.FormKC);
        var sb = new StringBuilder(nfkc.Length);
        foreach (var c in nfkc) {
            if (c is not (' ' or '\t' or '\n' or '\r' or '\f' or '\v' or '\u00A0' or '\u3000')) {
                sb.Append(c);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>同じ市区町村で Key が同じになった法人のまとまり。</summary>
    public sealed record CollisionGroup(string CityCode, string Key, IReadOnlyList<EvaluatedEntity> Members) {
        /// <summary>まとまりができた理由。</summary>
        public CollisionCause Cause {
            get {
                if (this.Members.Select(m => m.Result.CoreName).Distinct(StringComparer.Ordinal).Count() > 1) {
                    return CollisionCause.KanaFolding;
                }

                if (this.Members.Select(m => m.Result.CorporateType).Distinct(StringComparer.Ordinal).Count() > 1) {
                    return CollisionCause.CorporateTypeDiffers;
                }

                if (this.Members.Select(m => m.Text).Distinct(StringComparer.Ordinal).Count() > 1) {
                    return CollisionCause.NotationOrPosition;
                }

                return CollisionCause.SameName;
            }
        }
    }

    /// <summary>Key が同じになった理由（上から優先）。</summary>
    public enum CollisionCause {
        /// <summary>CoreName が違うのに、カナの統一や記号の除去で同じ Key になった。</summary>
        KanaFolding,

        /// <summary>CoreName は同じで、法人格が違う（株式会社山田 と 有限会社山田）。</summary>
        CorporateTypeDiffers,

        /// <summary>法人格も同じで、表記か位置だけが違う（株式会社山田 と 山田株式会社）。</summary>
        NotationOrPosition,

        /// <summary>NFKC・空白の除去の後で、元から同じ名前。</summary>
        SameName,
    }

    /// <summary>閉鎖していない法人を、市区町村ごとに keySelector の値でまとめ、2法人以上のまとまりを返す。</summary>
    public List<CollisionGroup> FindCollisions(Func<EvaluatedEntity, string> keySelector) {
        var groups = new Dictionary<(string City, string Key), List<EvaluatedEntity>>();
        foreach (var e in this.Entities) {
            if (e.Record.IsClosed || e.Record.CityCode.Length == 0) {
                continue;
            }

            var k = (e.Record.CityCode, keySelector(e));
            if (!groups.TryGetValue(k, out var list)) {
                list = [];
                groups.Add(k, list);
            }

            list.Add(e);
        }

        return groups
            .Where(g => g.Value.Count > 1)
            .Select(g => new CollisionGroup(g.Key.City, g.Key.Key, g.Value))
            .ToList();
    }
}
