using Bounties;
using Districts;
using System.Runtime.CompilerServices;

static class Scenarios
{
    public static void Run(Action<string,bool> check)
    {
        var doctor = new Clinic();
        var patient = new Clinic.Patient();
        var panel = new Panel();
        void Visit(float now)
        {
            Clinic.Time.time=now;
            panel.Select(new DialogOption("Checkup",()=>doctor.Treat(patient),
                doctor.Available() ? null : "Already had a look."));
        }
        Visit(500);
        check("clinic requests 35 percent of max health",patient.Requested==35);
        Visit(800);
        check("exactly 300 seconds still blocked",patient.Requested==35 && panel.Reply=="Already had a look.");
        Visit(801);
        check("301 seconds allows second treatment",patient.Requested==70);
        var job=RuntimeHelpers.GetUninitializedObject(typeof(BountyDefinition)) as BountyDefinition;
        Warrant.State=ContractState.None;
        check("unclaimed warrant eligible", Warrant.CanAccept(job));
        Warrant.State=ContractState.TargetDown;
        check("downed target allows proof check, no duplicate acceptance",Warrant.IsOpen(Warrant.State) && !Warrant.CanAccept(job));
        Warrant.State=ContractState.Paid;
        check("closed warrant rejects claim and nonrepeatable job", !Warrant.IsOpen(Warrant.State) && !Warrant.CanAccept(job));
        job.repeatable=true;
        check("repeatable job can reopen without paying twice",Warrant.CanAccept(job) && !Warrant.IsOpen(Warrant.State));
    }
}
