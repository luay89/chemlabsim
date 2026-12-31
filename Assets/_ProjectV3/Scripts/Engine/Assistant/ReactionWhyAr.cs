// ChemLabSim v3 — why a reaction happens, in Arabic
// Two or three short sentences built from the reaction's own data: the driving force read from the
// equation (ions that form water, a solid or a gas; a more reactive metal; burning; heat breaking a
// compound; current), then the heat from ΔH° when it is sourced. When the reaction did not run, the
// condition that was missing comes first. Plain text with formulas in Unicode (H₂O), because
// Arabic lines are reordered for display (ArabicText).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ChemLabSimV3.Engine.Chemistry;

namespace ChemLabSimV3.Engine.Assistant
{
    public enum DrivingForce
    {
        Dissolving, Electrolysis, AcidBase, Precipitation, AcidCarbonate, MetalAcid, MetalWater, GasFromIons,
        MetalDisplacement, HalogenDisplacement, Combustion, ThermalDecomposition, CatalyticDecomposition,
        MilkCurdling, OxideAcid, CarbonicAcid, OxideWater, OxideOxide, ActsAsAcid, AmmoniaTakesProton, AmmoniaInWater, WeakAcidForms, WeakAcidIonises,
        SlightlySoluble, Dilution, IndicatorColour, VolatileAcid, Dehydration, ThiosulfateBreaks,
        Addition, Substitution, Esterification, Saponification, Complex, ElectronTransfer, Other
    }

    public static class ReactionWhyAr
    {
        // ── Driving force ──────────────────────────────────────────────

        public static DrivingForce ForceOf(ReactionEntry r)
        {
            var left = Chemicals(r?.reactants);
            var right = Chemicals(r?.products);
            if (left.Count == 0 || right.Count == 0) return DrivingForce.Other;

            if (ElectricityCondition.IsElectrolysis(r)) return DrivingForce.Electrolysis;
            if (left.Any(c => c.formula == "Milk")) return DrivingForce.MilkCurdling;
            if (r.reactionType == "Hydrolysis" && left.Any(c => c.formula == "NaOH") && right.Count == 2) return DrivingForce.Saponification;
            if (Same(left, right)) return left.Any(c => right.Any(p => p.formula == c.formula && p.state == "aq" && c.state != "aq"))
                ? DrivingForce.Dissolving : DrivingForce.Dilution;
            if (left.Any(c => c.formula == "C20H14O4")) return DrivingForce.IndicatorColour;
            if (left.Count == 1 && r.reactionType == "Dissociation") return DrivingForce.WeakAcidIonises;
            if (left.Count == 1 && r.reactionType == "Equilibrium" && left[0].state == "s" && right.All(c => c.state == "aq")) return DrivingForce.SlightlySoluble;
            if (left.Any(c => c.formula == "Na2S2O3") && right.Any(c => c.formula == "S")) return DrivingForce.ThiosulfateBreaks;
            if (left.Any(c => c.formula == "C12H22O11") && left.Any(c => c.formula == "H2SO4") && right.Any(c => c.formula == "C")) return DrivingForce.Dehydration;

            if (left.Any(c => c.formula == "CO2") && left.Any(c => c.formula == "H2O") && left.Any(c => c.formula.Contains("CO3"))) return DrivingForce.CarbonicAcid;

            var net = NetIonicEquation.Of(r);
            bool acid = net.Left.Any(t => t.Species == "H+") || left.Any(c => WeakAcids.Contains(c.formula));
            bool hydroxide = net.Left.Any(t => t.Species == "OH-");
            bool water = right.Any(c => c.formula == "H2O");
            var gas = right.FirstOrDefault(c => c.state == "g");
            bool newSolid = right.Any(c => c.state == "s" && left.All(l => l.formula != c.formula));
            var metal = left.FirstOrDefault(c => c.state == "s" && IsElement(c.formula) && Metals.Contains(c.formula));

            if (left.Any(c => c.formula == "O2") && (r.reactionType == "Combustion" || r.activationTempC > 100f)) return DrivingForce.Combustion;
            if (metal == null && hydroxide && gas != null && gas.formula == "H2") return DrivingForce.ElectronTransfer;   // Si in a base
            if (left.Count == 1) return r.requiresCatalyst ? DrivingForce.CatalyticDecomposition
                                      : r.activationTempC > 60f ? DrivingForce.ThermalDecomposition : DrivingForce.Other;
            if (r.reactionType == "Catalytic Decomposition") return DrivingForce.CatalyticDecomposition;
            if (metal != null && acid && gas != null && gas.formula == "H2") return DrivingForce.MetalAcid;
            if (metal != null && gas != null && gas.formula == "H2" && (hydroxide || left.Any(c => c.formula == "H2O"))) return DrivingForce.MetalWater;
            if (metal != null && left.Any(c => c.state == "aq" && c != metal) && right.Any(c => c.state == "s" && Metals.Contains(c.formula)))
                return DrivingForce.MetalDisplacement;
            if (left.Any(c => Halogens.Contains(c.formula)) && right.Any(c => Halogens.Contains(c.formula))) return DrivingForce.HalogenDisplacement;
            if (acid && gas != null && gas.formula == "CO2" && left.Any(c => c.formula.Contains("CO3"))) return DrivingForce.AcidCarbonate;
            if (acid && water && gas == null && left.Any(c => IsMetalOxide(c.formula))) return DrivingForce.OxideAcid;
            if (left.Any(c => IsAmmonium(c.formula)) && right.Any(c => c.formula == "NH3")) return DrivingForce.GasFromIons;
            if (left.Any(c => c.formula == "NH3") && right.Count == 1 && IsAmmonium(right[0].formula)) return DrivingForce.AmmoniaTakesProton;
            if (water && left.Any(c => ActsAsAcid(c.formula) && left.Any(b => b != c && IsBase(b)))) return DrivingForce.ActsAsAcid;
            if (left.Any(IsBase) && water && r.reactionType == "Neutralization") return DrivingForce.AcidBase;
            if (acid && gas == null && right.Any(c => c.formula == "HClO") && left.Any(c => c.formula == "NaClO")) return DrivingForce.WeakAcidForms;
            if (acid && right.Any(c => WeakAcids.Contains(c.formula)) && r.reactionType == "Neutralization") return DrivingForce.WeakAcidForms;
            if (left.Any(c => c.formula == "H2SO4") && gas != null && r.reactionType == "Gas Evolution") return DrivingForce.VolatileAcid;
            if (newSolid && r.reactionType == "Precipitation") return DrivingForce.Precipitation;
            if (left.Any(c => c.formula == "NH3") && left.Any(c => c.formula == "H2O")) return DrivingForce.AmmoniaInWater;
            if (left.Any(c => c.formula == "C2H4") && right.Count == 1) return DrivingForce.Addition;
            if (left.Any(c => c.formula == "H2O") && left.Any(c => (c.formula.EndsWith("O") && c.formula != "H2O") || c.formula == "P2O5" || c.formula == "CO2" || c.formula == "SO3" || c.formula == "SO2")
                && left.Count == 2 && right.Count == 1) return DrivingForce.OxideWater;
            if (left.Count == 2 && right.Count == 1 && r.reactionType == "Synthesis" && left.All(c => c.formula.Contains("O") && !c.formula.Contains("H")))
                return DrivingForce.OxideOxide;
            if (r.reactionType == "Addition") return DrivingForce.Addition;
            if (r.reactionType == "Substitution") return DrivingForce.Substitution;
            if (r.reactionType == "Esterification") return DrivingForce.Esterification;
            if (r.reactionType == "Complexation") return DrivingForce.Complex;
            if (r.reactionType == "Redox" || r.reactionType == "Reduction" || r.reactionType == "Oxidation" || r.reactionType == "Single Displacement"
                || (r.reactionType == "Synthesis" && left.All(c => IsElement(c.formula)))) return DrivingForce.ElectronTransfer;
            return DrivingForce.Other;
        }

        // ── Text ───────────────────────────────────────────────────────

        public static string Explain(ReactionEntry r)
        {
            if (r == null) return string.Empty;
            var sb = new StringBuilder(Force(r, ForceOf(r)));
            string heat = Heat(r, ForceOf(r) == DrivingForce.Dissolving ? "الذوبان" : "التفاعل");
            if (heat.Length > 0) sb.Append(' ').Append(heat);
            return sb.ToString();
        }

        /// <summary>Why a known reaction did not start, or only ran partly, under the student's conditions.</summary>
        public static string WhyNot(ReactionEntry r, ReactionEvaluationResult result, float temperatureC, bool hasCurrent, bool hasCatalyst)
        {
            if (r == null) return string.Empty;
            var missing = new List<string>();
            if (ElectricityCondition.IsElectrolysis(r) && !hasCurrent) missing.Add("تشغيل التيار الكهربائي، فهذا تحليل كهربائي");
            if (r.requiresCatalyst && !hasCatalyst) missing.Add("إضافة الحفّاز");
            if (result.ActivationNotReached || result.LowTemperature)
                missing.Add($"رفع الحرارة إلى {result.ActivationThresholdC:0} °C على الأقل (هي الآن {temperatureC:0} °C)");
            if (result.MediumMismatch) missing.Add(r.requiredMedium == "Acidic" ? "وسط حمضي" : r.requiredMedium == "Basic" ? "وسط قاعدي" : "وسط متعادل");
            if (result.LowContactQuality) missing.Add(ContactModel.HasSolidReactant(r) ? "طحن المادة الصلبة وزيادة التحريك" : "زيادة التحريك");
            bool partly = result.IsValid && result.Status == ReactionStatus.Partial;
            string head = partly ? "جرى التفاعل جزئياً فقط." : "لم يبدأ التفاعل في هذه الظروف.";
            return missing.Count == 0 ? head : head + " يلزم: " + string.Join("، و", missing) + ".";
        }

        /// <summary>No reaction in the database: say only that, not that nothing would happen in reality.</summary>
        public static string NoReaction(IReadOnlyList<string> reagents)
            => reagents != null && reagents.Count == 1
                ? $"لا يسجّل المختبر تفككاً للمادة {Unicode(reagents[0])} وحدها. أضف مادة ثانية."
                : "لا يوجد في قاعدة بيانات المختبر تفاعل بين هذه المواد. هذا لا يعني أن خلطها آمن في الواقع.";

        private static string Force(ReactionEntry r, DrivingForce force)
        {
            var left = Chemicals(r.reactants);
            var right = Chemicals(r.products);
            string solid = Unicode(right.FirstOrDefault(c => c.state == "s" && left.All(l => l.formula != c.formula))?.formula);
            string gas = Unicode(right.FirstOrDefault(c => c.state == "g")?.formula);
            string metal = Unicode(left.FirstOrDefault(c => Metals.Contains(c.formula))?.formula);

            switch (force)
            {
                case DrivingForce.Dissolving:
                    return DissolvesAsIons(right)
                        ? "هذا ذوبان لا تفاعل كيميائي: تحيط جزيئات الماء القطبية بالأيونات وتفصلها بعضها عن بعض."
                        : "هذا ذوبان لا تفاعل كيميائي: تنتشر جزيئات المادة بين جزيئات الماء.";
                case DrivingForce.Electrolysis:
                    return "التيار الكهربائي يفرض تفاعلاً لا يحدث تلقائياً: تُختزل مادة عند المهبط وتتأكسد أخرى عند المصعد.";
                case DrivingForce.AcidBase:
                    return "يمنح الحمض بروتوناً (H⁺) إلى القاعدة فيتكوّن الماء، وهو جزيء ثابت جداً. تكوّن الماء هو ما يدفع التفاعل."
                         + (solid.Length > 0 ? $" ويترسب أيضاً {solid} لأنه قليل الذوبان." : string.Empty);
                case DrivingForce.Precipitation:
                    return left.Any(c => c.formula == "C18H35O2Na")
                        ? (right.Any(c => c.formula == "C18H36O2")
                            ? "يمنح الحمض بروتوناً لأيون الستيارات فيتحول إلى حمض دهني بلا شحنة، لا يذوب في الماء فينفصل. لذلك يفقد الصابون مفعوله في وسط حمضي."
                            : $"ترتبط أيونات الفلز بأيونات الصابون فتكوّن {solid}، وهو لا يذوب في الماء. الطبقة البيضاء التي يتركها الصابون في الماء العسر تتكوّن هكذا من الكالسيوم والمغنيسيوم.")
                        : $"تلتقي في المحلول أيونات تجاذبها أقوى من قدرة الماء على إبقائها ذائبة، فتتحد ويترسب {solid} الذي يكاد لا يذوب.";
                case DrivingForce.AcidCarbonate:
                    return "يمنح الحمض بروتونات للكربونات فيتكوّن حمض الكربونيك، وهو غير ثابت ويتفكك فوراً إلى ماء وغاز CO₂. خروج الغاز يمنع التفاعل من الرجوع."
                         + (solid.Length > 0 ? $" ويبقى {solid} صلباً لأنه قليل الذوبان." : string.Empty);
                case DrivingForce.MetalAcid:
                    return $"الفلز {metal} أنشط من الهيدروجين، فيعطي إلكتروناته لأيونات H⁺. تتحول الأيونات إلى غاز H₂ ويذوب الفلز على شكل أيونات.";
                case DrivingForce.MetalWater:
                    if (left.Any(IsBase))
                        return $"تذيب القاعدة طبقة الأكسيد التي تحمي {metal}، فيصل الفلز إلى الماء ويعطيه إلكتروناته ويخرج غاز H₂.";
                    return left.Any(c => c.formula == "H2O" && c.state == "g")
                        ? $"الفلز {metal} أنشط من الهيدروجين، فينتزع الأكسجين من بخار الماء الساخن ويحرر غاز H₂."
                        : $"الفلز {metal} نشط جداً ويفقد إلكتروناته بسهولة، فيختزل الماء إلى غاز H₂.";
                case DrivingForce.GasFromIons:
                    return "تنزع أيونات OH⁻ بروتوناً من أيون الأمونيوم NH₄⁺ فيتكوّن ماء وغاز NH₃. خروج الغاز يدفع التفاعل إلى الأمام.";
                case DrivingForce.MetalDisplacement:
                    return $"الفلز {metal} أنشط، أي يفقد إلكتروناته أسهل، فيعطيها لأيونات الفلز الأقل نشاطاً. يذوب الأول ويترسب الثاني فلزاً صلباً.";
                case DrivingForce.HalogenDisplacement:
                    return "الهالوجين الأعلى في المجموعة يجذب الإلكترونات بقوة أكبر، فيأخذها من أيونات الهالوجين الأسفل ويحل محلها.";
                case DrivingForce.Combustion:
                    return "تتحد المادة مع الأكسجين وتتكوّن روابط أقوى من الروابط الأولى، والفرق يخرج حرارة وضوءاً. لا بد من حرارة في البداية لكسر الروابط الأولى.";
                case DrivingForce.ThermalDecomposition:
                    return "تكسر الحرارة روابط المركّب فيتفكك إلى مواد أبسط"
                         + (gas.Length > 0 ? $"، ويخرج منها غاز {gas} فلا تعود المواد كما كانت." : ".");
                case DrivingForce.CatalyticDecomposition:
                    return "المادة غير ثابتة وتتفكك ببطء وحدها. يفتح الحفّاز مساراً بطاقة تنشيط أقل فيسرع التفكك، ولا يُستهلك.";
                case DrivingForce.MilkCurdling:
                    return "جسيمات الكازين في الحليب سالبة الشحنة فيتنافر بعضها مع بعض وتبقى معلقة. يضيف الحمض أيونات H⁺ تعادل الشحنة، فتتجمع قرب pH 4.6 وتنفصل كتلاً بيضاء.";
                case DrivingForce.OxideAcid:
                    return "أكسيد الفلز قاعدي: يأخذ أيون الأكسيد بروتونات الحمض ويكوّن ماء، وتنطلق أيونات الفلز في المحلول."
                         + (solid.Length > 0 ? $" ثم يترسب {solid} لأنه قليل الذوبان." : string.Empty);
                case DrivingForce.CarbonicAcid:
                    return "يكوّن CO₂ مع الماء حمض الكربونيك، فيمنح بروتوناً لأيون الكربونات CO₃²⁻ ويصبح كلاهما أيونات HCO₃⁻، وأملاحها أكثر ذوباناً.";
                case DrivingForce.OxideWater:
                    return right.Any(c => c.formula.EndsWith("OH") || c.formula.Contains("(OH)"))
                        ? "أكسيد الفلز قاعدي: يتحد أيون الأكسيد مع الماء فيعطي هيدروكسيداً."
                        : "أكسيد اللافلز حمضي: يتحد مع الماء فيعطي حمضاً.";
                case DrivingForce.Saponification:
                    return right.Any(c => c.formula == "C18H35O2Na")
                        ? "تهاجم أيونات OH⁻ روابط الإستر في الدهن فتقطعه إلى غليسرول وأملاح أحماض دهنية، وهذه الأملاح هي الصابون."
                        : "تهاجم أيونات OH⁻ رابطة الإستر فتقطعها إلى كحول وملح الحمض الكربوكسيلي.";
                case DrivingForce.Complex:
                    return "ترتبط جزيئات أو أيونات بأيون الفلز المركزي وتكوّن أيوناً معقداً ثابتاً، ولونه هو الذي يتغير أمامك.";
                case DrivingForce.ElectronTransfer:
                    return "تنتقل إلكترونات من مادة تفقدها بسهولة (تتأكسد) إلى مادة تجذبها أقوى (تُختزل)، وهذا الانتقال يدفع التفاعل."
                         + (left.Any(c => c.formula == "NaClO") && gas.Length > 0 && gas != "O₂"
                            ? $" الغاز الناتج {gas} سام، لذلك لا يُخلط المبيّض بالأحماض أو الأمونيا أبداً." : string.Empty);
                case DrivingForce.OxideOxide:
                    return "يتحد أكسيد فلز قاعدي مع أكسيد لافلز حمضي: يأخذ الثاني أيون الأكسيد من الأول فيتكوّن ملح.";
                case DrivingForce.ActsAsAcid:
                    return $"يتصرف {Unicode(left.First(c => ActsAsAcid(c.formula)).formula)} هنا كحمض: ترتبط به أيونات OH⁻ فيتكوّن أيون سالب وماء."
                         + (solid.Length > 0 ? $" ثم يترسب {solid} لأنه قليل الذوبان." : string.Empty);
                case DrivingForce.AmmoniaTakesProton:
                    return "في جزيء الأمونيا زوج إلكترونات حر يرتبط ببروتون الحمض، فيتكوّن أيون الأمونيوم NH₄⁺. الأمونيا هنا قاعدة مع أنها لا تحوي OH⁻.";
                case DrivingForce.AmmoniaInWater:
                    return "الأمونيا شديدة الذوبان في الماء لأنها ترتبط به بروابط هيدروجينية، ويأخذ جزء قليل من جزيئاتها بروتوناً من الماء فيصبح المحلول قاعدياً.";
                case DrivingForce.WeakAcidForms:
                    return "يفضّل البروتون الارتباط بأيون الحمض الضعيف، فيتكوّن حمض ضعيف يبقى معظمه جزيئات غير متأينة.";
                case DrivingForce.WeakAcidIonises:
                    return "هذا حمض ضعيف: يفقد جزء قليل من جزيئاته بروتوناً في الماء، وتعود الأيونات فتتحد، فيثبت التوازن بينهما.";
                case DrivingForce.SlightlySoluble:
                    return "المادة قليلة الذوبان: تنفصل أيونات قليلة عن البلورة ويعود مثلها إليها، فيثبت التوازن.";
                case DrivingForce.Dilution:
                    return "هذا تخفيف لا تفاعل كيميائي: تتوزع المادة الذائبة نفسها في حجم أكبر من الماء فيقل تركيزها.";
                case DrivingForce.IndicatorColour:
                    return "تنزع القاعدة بروتونات من جزيء الكاشف فيتغير ترتيب روابطه، ويصبح قادراً على امتصاص الضوء المرئي فيظهر لونه.";
                case DrivingForce.VolatileAcid:
                    return $"حمض الكبريتيك أقل تطايراً من {gas}، فيمنح البروتون لأيون الملح ويخرج {gas} غازاً.";
                case DrivingForce.Dehydration:
                    return "حمض الكبريتيك المركّز شديد الجذب للماء، فينتزع من السكر الهيدروجين والأكسجين على شكل ماء ويبقى الكربون الأسود.";
                case DrivingForce.ThiosulfateBreaks:
                    return "أيون الثيوكبريتات غير ثابت في الوسط الحمضي، فيتفكك إلى كبريت صلب يعكّر المحلول وغاز SO₂.";
                case DrivingForce.Addition:
                    return "في الجزيء رابطة كربون متعددة غنية بالإلكترونات. تنفتح هذه الرابطة وترتبط الذرات الجديدة بطرفيها.";
                case DrivingForce.Substitution:
                    return "تحل ذرة أو مجموعة محل أخرى في الجزيء العضوي، ويبقى هيكل الكربون كما هو.";
                case DrivingForce.Esterification:
                    return "يتحد الحمض الكربوكسيلي مع الكحول فيتكوّن إستر ويخرج جزيء ماء. التفاعل عكوس، والحمض المضاف حفّاز.";
                default:
                    return "يعاد ترتيب الذرات: تنكسر روابط في المواد المتفاعلة وتتكوّن روابط جديدة في النواتج.";
            }
        }

        private static string Heat(ReactionEntry r, string process)
        {
            if (!Calorimetry.HasSourcedEnthalpy(r) || Math.Abs(r.enthalpyKJPerMol) < 1f) return string.Empty;
            string value = Math.Abs(r.enthalpyKJPerMol).ToString("0.#", CultureInfo.InvariantCulture);
            return r.enthalpyKJPerMol < 0f
                ? $"{process} طارد للحرارة: ينطلق {value} kJ لكل مول من التفاعل."
                : $"{process} ماص للحرارة: يأخذ {value} kJ لكل مول من التفاعل من محيطه.";
        }

        // ── Helpers ────────────────────────────────────────────────────

        private static readonly HashSet<string> WeakAcids = new HashSet<string> { "CH3COOH", "H3PO4", "HF", "C6H8O7", "H2CO3", "H2SO3" };
        private static readonly HashSet<string> Halogens = new HashSet<string> { "F2", "Cl2", "Br2", "I2" };
        private static readonly HashSet<string> Metals = new HashSet<string>
        { "Li", "Na", "K", "Mg", "Ca", "Al", "Zn", "Fe", "Ni", "Sn", "Pb", "Cu", "Ag", "Mn", "Cr", "Ba", "Pt" };

        private static List<ReactionChemical> Chemicals(List<ReactionChemical> side)
            => (side ?? new List<ReactionChemical>()).Where(c => c != null && !string.IsNullOrEmpty(c.formula)).ToList();

        private static bool Same(List<ReactionChemical> a, List<ReactionChemical> b)
            => new HashSet<string>(a.Select(c => c.formula)).SetEquals(b.Select(c => c.formula));

        private static bool DissolvesAsIons(List<ReactionChemical> right)
            => right.Any(c => c.state == "aq" && NetIonicEquation.IsStrongElectrolyte(c.formula));

        private static bool IsElement(string formula)
        {
            int capitals = formula.Count(char.IsUpper);
            return capitals == 1 && !formula.Contains("(");
        }

        private static bool IsBase(ReactionChemical c)
            => !c.formula.StartsWith("C") && (c.formula.EndsWith("OH") || c.formula.EndsWith("(OH)2") || c.formula.EndsWith("(OH)3"))
               || c.formula == "Ca(OH)2";

        private static bool IsAmmonium(string formula) => formula.Contains("NH4") && formula != "NH4OH";

        /// <summary>Oxides, Al(OH)3 and dichromate: they take up OH⁻ although they have no acidic hydrogen.</summary>
        private static bool ActsAsAcid(string formula)
            => formula == "Al(OH)3" || formula == "K2Cr2O7" || formula == "CO2" || formula == "SO2" || formula == "SO3" || formula == "P2O5"
               || formula == "SiO2" || formula == "ZnO" || formula == "Al2O3";

        private static bool IsMetalOxide(string formula)
        {
            foreach (string m in Metals)
                if (formula.StartsWith(m, StringComparison.Ordinal) && System.Text.RegularExpressions.Regex.IsMatch(formula.Substring(m.Length), "^[0-9]*O[0-9]*$"))
                    return true;
            return false;
        }

        /// <summary>Formula with Unicode subscripts: "Ca(OH)2" → "Ca(OH)₂".</summary>
        public static string Unicode(string formula)
        {
            if (string.IsNullOrEmpty(formula)) return string.Empty;
            var sb = new StringBuilder(formula.Length);
            for (int i = 0; i < formula.Length; i++)
                sb.Append(char.IsDigit(formula[i]) && i > 0 ? (char)('₀' + (formula[i] - '0')) : formula[i]);
            return sb.ToString();
        }
    }
}
