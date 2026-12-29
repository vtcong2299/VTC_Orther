---
name: agent-1
description: Giao việc cho đúng 1 subagent. Chỉ chạy khi user gõ /agent-1.
argument-hint: "<việc cần làm>"
disable-model-invocation: true
---

# /agent-1

**Reply to the user in Vietnamese.**

Task: $ARGUMENTS

If the task is empty, use the task just discussed in this conversation; if there is none, ask what to do.

Number of agents: exactly 1. Give it the whole task, even if the task could be split.

Act as manager: follow the section `Manager và subagent` in the project's `CLAUDE.md` for splitting, prompts, user approval and
checking results. This command covers this task and its follow-up fixes only; the next new task without a command uses no agent.
