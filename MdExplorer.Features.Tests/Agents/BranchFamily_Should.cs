using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// La parentela dei rami (F2 del ramo del workflow): dedotta solo quando ha un verso, ambigua quando la storia va bene
    /// in tutti e due i sensi. Le linee principali sono scritte a mano, dalla punta in giù.
    /// </summary>
    [TestClass]
    public class BranchFamily_Should
    {
        private static BranchInput B(string name, params string[] chain) => new() { Name = name, Chain = chain };

        private static Dictionary<string, BranchNode> Run(string root, IReadOnlyDictionary<string, BranchOrigin> certain,
            IReadOnlyDictionary<string, string> reflog, params BranchInput[] branches)
            => BranchFamily.Build(branches, root, certain, reflog).ToDictionary(n => n.Name);

        private static readonly BranchInput Main = B("main", "r3", "r2", "r1", "r0");

        [TestMethod]
        public void Go_down_from_the_default_branch_one_level_at_a_time()
        {
            var f = Run("main", null, null, Main,
                B("feat", "f2", "f1", "r2", "r1", "r0"),
                B("altro", "a1", "r1", "r0"));
            Assert.AreEqual(BranchCertainty.Root, f["main"].Certainty);
            Assert.AreEqual("main", f["feat"].Parent);
            Assert.AreEqual(BranchCertainty.Deduced, f["feat"].Certainty);
            Assert.AreEqual(BranchFamily.EvidenceMainLine, f["feat"].Evidence);
            Assert.AreEqual("main", f["altro"].Parent);

            // Un ramo che si separa da feat sopra il punto in cui feat è nato: con feat ancorato si deduce; senza, no.
            var sub = B("sub", "s1", "f1", "r2", "r1", "r0");
            var without = Run("main", null, null, Main, B("feat", "f2", "f1", "r2", "r1", "r0"), sub);
            Assert.AreEqual(BranchCertainty.Ambiguous, without["sub"].Certainty, "feat e sub condividono f1: chi è nato da chi?");
            Assert.AreEqual(BranchCertainty.Ambiguous, without["feat"].Certainty);
            var certain = new Dictionary<string, BranchOrigin> { ["feat"] = new() { Branch = "feat", From = "main", Commit = "r2", Kind = BranchKind.TitleBar } };
            var with = Run("main", certain, null, Main, B("feat", "f2", "f1", "r2", "r1", "r0"), sub);
            Assert.AreEqual("feat", with["sub"].Parent, "si separa da feat dentro i suoi commit propri");
            Assert.AreEqual(BranchCertainty.Deduced, with["sub"].Certainty);
        }

        [TestMethod]
        public void Leave_ambiguous_two_branches_that_could_be_born_from_each_other()
        {
            var f = Run("main", null, null, Main,
                B("c", "c2", "c1", "r1", "r0"),
                B("b", "b1", "c1", "r1", "r0"));
            Assert.AreEqual(BranchCertainty.Ambiguous, f["c"].Certainty);
            Assert.AreEqual(BranchCertainty.Ambiguous, f["b"].Certainty);
            CollectionAssert.AreEqual(new[] { "c" }, f["b"].Candidates.ToArray());
            Assert.IsNull(f["b"].Parent);
        }

        [TestMethod]
        public void Leave_ambiguous_branches_with_the_same_tip()
        {
            var f = Run("main", null, null, Main,
                B("feat", "f1", "r2", "r1", "r0"),
                B("gemello", "f1", "r2", "r1", "r0"));
            Assert.AreEqual(BranchCertainty.Ambiguous, f["feat"].Certainty);
            CollectionAssert.AreEqual(new[] { "gemello", "main" }, f["feat"].Candidates.ToArray(), "l'uno dall'altro, o tutti e due da main");
        }

        [TestMethod]
        public void Let_twins_with_the_same_tip_still_anchor_the_branches_born_from_them()
        {
            // develop è nato da main (registrato); f1 e f2 da develop, f2 senza commit propri (gemello di develop), registrato.
            var develop = B("develop", "d3", "d2", "d1", "r3", "r2", "r1", "r0");
            var certain = new Dictionary<string, BranchOrigin>
            {
                ["develop"] = new() { Branch = "develop", From = "main", Commit = "r3", Kind = BranchKind.TitleBar },
                ["f2"] = new() { Branch = "f2", From = "develop", Commit = "d3", Kind = BranchKind.TitleBar },
            };
            var f = Run("main", certain, null, Main, develop,
                B("f2", "d3", "d2", "d1", "r3", "r2", "r1", "r0"),
                B("f1", "x1", "d2", "d1", "r3", "r2", "r1", "r0"),
                B("f0", "y1", "d1", "r3", "r2", "r1", "r0"));
            Assert.AreEqual("main", f["develop"].Parent);
            Assert.AreEqual(BranchCertainty.Certain, f["f2"].Certainty);
            Assert.AreEqual("develop", f["f1"].Parent, "il gemello registrato non toglie a develop il ruolo di padre");
            Assert.AreEqual("develop", f["f0"].Parent, "f1 contiene d1 solo come storia di develop");

            // Senza registro su develop, develop e f1 vanno bene in tutti e due i sensi (si separano in d2 e proseguono
            // entrambi): develop non si ancora, e i suoi figli restano in dubbio.
            certain.Remove("develop");
            var h = Run("main", certain, null, Main, develop,
                B("f2", "d3", "d2", "d1", "r3", "r2", "r1", "r0"),
                B("f1", "x1", "d2", "d1", "r3", "r2", "r1", "r0"));
            Assert.AreEqual(BranchCertainty.Ambiguous, h["develop"].Certainty);
            Assert.AreEqual(BranchCertainty.Ambiguous, h["f1"].Certainty);

            // Senza il registro f2 e develop sono gemelli senza capo: i figli restano in dubbio tra i due.
            var g = Run("main", null, null, Main, develop,
                B("f2", "d3", "d2", "d1", "r3", "r2", "r1", "r0"),
                B("f1", "x1", "d2", "d1", "r3", "r2", "r1", "r0"));
            CollectionAssert.AreEqual(new[] { "develop", "f2" }, g["f1"].Candidates.ToArray());
            Assert.AreEqual(BranchCertainty.Ambiguous, g["develop"].Certainty);
        }

        [TestMethod]
        public void Not_deduce_anything_without_a_known_starting_point()
        {
            var f = Run(null, null, null, Main, B("feat", "f1", "r2", "r1", "r0"));
            Assert.IsTrue(f.Values.All(n => n.Certainty == BranchCertainty.Ambiguous), "senza radice né registro la storia è simmetrica");
        }

        [TestMethod]
        public void Trust_the_record_of_MDE_and_build_on_it()
        {
            var certain = new Dictionary<string, BranchOrigin>
            {
                ["b"] = new() { Branch = "b", From = "main", Commit = "r1", Kind = BranchKind.TitleBar },
            };
            var f = Run("main", certain, null, Main,
                B("c", "c2", "c1", "r1", "r0"),
                B("b", "b1", "c1", "r1", "r0"));
            Assert.AreEqual(BranchCertainty.Certain, f["b"].Certainty);
            Assert.AreEqual("main", f["b"].Parent);
            Assert.AreEqual("b", f["c"].Parent, "c si separa da b dentro i commit propri di b");
            Assert.AreEqual(BranchCertainty.Deduced, f["c"].Certainty);
        }

        [TestMethod]
        public void Use_what_git_wrote_on_this_computer_when_it_names_a_branch()
        {
            var f = Run("main", null, new Dictionary<string, string> { ["b"] = "c" }, Main,
                B("c", "c2", "c1", "r1", "r0"),
                B("b", "b1", "c1", "r1", "r0"));
            Assert.AreEqual("c", f["b"].Parent);
            Assert.AreEqual(BranchFamily.EvidenceReflog, f["b"].Evidence);
            Assert.AreEqual(BranchCertainty.Ambiguous, f["c"].Certainty, "c ha b come candidato più vicino, che non lo spiega");
        }

        [TestMethod]
        public void Break_a_loop_of_contradicting_records()
        {
            var certain = new Dictionary<string, BranchOrigin>
            {
                ["x"] = new() { Branch = "x", From = "y", Commit = "r1", Kind = BranchKind.TitleBar },
                ["y"] = new() { Branch = "y", From = "x", Commit = "r1", Kind = BranchKind.TitleBar },
            };
            var f = Run("main", certain, null, Main, B("x", "x1", "r1", "r0"), B("y", "y1", "r1", "r0"));
            Assert.IsTrue(f["x"].Certainty == BranchCertainty.Ambiguous || f["y"].Certainty == BranchCertainty.Ambiguous);
        }
    }
}
