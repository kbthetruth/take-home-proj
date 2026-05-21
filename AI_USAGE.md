# AI Usage

## What I Used

Claude Code (Opus model) for planning, code generation, tests, and doc drafts.

## My Workflow

I didn't jump straight into code. First I had Claude draft a build plan — project structure, fake data, workflow steps, security approach. Then I went back and forth with it, checking the plan against the exercise requirements line by line. That back-and-forth caught six real gaps before I wrote a single method. Way cheaper than finding them in code.

Once the plan was solid, Claude generated the initial implementation. Models, services, orchestrator, tests — all based on the decisions we'd already locked in.

After that first pass I ran two separate reviews: one for code quality, one for spec compliance. Both found things worth fixing. Dead code in the action registry. A missing field in the output model. A design inconsistency where action risk was declared but never actually used. I fixed all of it before calling it done.

Claude also drafted the four required docs. I rewrote sections for accuracy and to make sure they sounded like me.

## Where AI Helped

- Service separation that maps cleanly to the exercise's required functions
- Model validation matching the exact output shape from the exercise spec
- Tenant isolation by construction — Dictionary partitioning with no cross-tenant path possible
- The action registry pattern, which makes adding new actions a one-liner
- Taint flagging for prompt injection — detection happens in search, decisions happen in risk evaluation

## Where AI Missed (and What I Fixed)

**Approval gate was over-complicated.** Claude designed a secondary role lookup for the approver, but the exercise signature only has one `role` field — the caller's. I caught this while comparing the plan to the spec and simplified it.

**Output model was incomplete.** First draft left out `recommendation` and `requiresApproval`. Both are in the exercise's example JSON. Caught during plan review.

**No LLM trust boundary.** The first plan didn't mention where an LLM would fit. For an AI-focused exercise, that's a miss. I added the `LlmStub.cs` to make the trust boundary visible in the code itself.

**Dead code in the action registry.** Claude created `InherentRisk` on each action definition and a `GetActionRisk()` method, then never wired either one into the risk evaluation. Found during code review. I connected it so final risk = max(evidence risk, action inherent risk).

**Raw evidence in audit logs.** The initial version logged full evidence objects in audit events. I changed it to document IDs only. If malicious content ends up in your audit trail, you've got a log injection problem. That was my call after thinking through the threat model.

**Too many test files.** Original plan split tests across five files. I collapsed everything into one. The exercise cares about coverage of failure modes, not file organization.

## Decisions I Made (Not the AI)

- **C# / .NET 8.** Matches Litera's core stack directly. Console app keeps it simple — no ASP.NET overhead for a demo.
- **CLI over HTTP server.** The spec says "backend/API/CLI." A CLI is cleaner for demonstrating scenarios — no server startup, no HTTP overhead, just run it and read the output.
- **Records for immutability.** C# records give you value equality and immutability out of the box. Right tool for models that shouldn't change after creation.
- **LLM stub as documentation, not a mock.** The exercise permits mocking. But a well-documented trust boundary that explains where the LLM fits, why its output is untrusted, and how the deterministic engine overrides it — that shows more judgment than a fake API call.
- **Deterministic risk engine with a "raise only" rule.** In a regulated context, an LLM should never be able to lower a risk assessment. Only raise it. That's a design principle, not a limitation.
- **Action inherent risk set to medium.** `markVendorApproved` is a significant action, but it's the evidence gaps that should push risk to high. Setting inherent risk to medium means the system works the way you'd expect: clean evidence = medium risk, missing evidence = high risk.

## Prompts That Worked Well

**Plan first, then stress-test it.** Instead of generating code right away, I had Claude draft a plan, then asked it to poke holes in that plan against the exercise requirements. This is the single most effective thing I did. Six gaps caught before any code existed.

**Design test data with full coverage in mind.** One prompt asking for fake data that covers all required cases — two tenants, missing evidence, a malicious snippet — produced data that exercises every code path. No iteration needed.

**Review from the interviewer's perspective.** Asking "what would an interviewer at a legal tech company notice?" got better results than a generic code review. It flagged dead code, missing comments at decision points, and an edge case with duplicate audit events.
