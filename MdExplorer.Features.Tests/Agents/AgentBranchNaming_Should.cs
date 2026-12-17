using System;
using MdExplorer.Features.Agents;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>16/12/2026: il ramo di un agente è agent/&lt;ramo di destinazione&gt;/&lt;agente&gt;, uguale in locale e su origin.</summary>
    [TestClass]
    public class AgentBranchNaming_Should
    {
        [TestMethod]
        public void Name_the_branch_after_the_round_branch_without_its_workflow_prefix()
        {
            Assert.AreEqual("agent/collaudo/migrazione-sepa/perimetro", AgentBranchNaming.WorkBranch("workflow/collaudo/migrazione-sepa", "perimetro"));
            Assert.AreEqual("agent/collaudo/migrazione-sepa-2/perimetro", AgentBranchNaming.WorkBranch("workflow/collaudo/migrazione-sepa-2", "perimetro"));
        }

        [TestMethod]
        public void Name_the_branch_after_an_ordinary_target_branch()
        {
            Assert.AreEqual("agent/main/wiki-curator", AgentBranchNaming.WorkBranch("main", "Wiki Curator"));
            Assert.AreEqual("agent/feature/x/wiki-curator", AgentBranchNaming.WorkBranch("feature/x", "wiki-curator"));
        }

        [TestMethod]
        public void Refuse_a_missing_target_branch()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => AgentBranchNaming.WorkBranch(" ", "perimetro"));
        }
    }
}
