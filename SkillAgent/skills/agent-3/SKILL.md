---
name: agent-3
description: Chia việc cho 3 subagent chạy song song. Chỉ chạy khi user gõ /agent-3.
argument-hint: "<việc cần làm>"
disable-model-invocation: true
---

# /agent-3

**Reply to the user in Vietnamese.**

Task: $ARGUMENTS

If the task is empty, use the task just discussed in this conversation; if there is none, ask what to do.

Number of agents: 3, launched in parallel in one turn, each with an independent part. Never more than 3.
If the task does not have 3 independent parts, use fewer and tell the user why in one line; do not invent work to fill the count.

Act as manager: follow the section `Manager và subagent` in the project's `CLAUDE.md` for splitting, prompts, user approval and
checking results. This command covers this task and its follow-up fixes only; the next new task without a command uses no agent.
