---
name: agent
description: Giao việc cho subagent, tự chọn 1 hay nhiều agent theo số phần độc lập. Chỉ chạy khi user gõ /agent.
argument-hint: "[số agent tối đa] <việc cần làm>"
disable-model-invocation: true
---

# /agent

**Reply to the user in Vietnamese.**

Task: $ARGUMENTS

If the task is empty, use the task just discussed in this conversation; if there is none, ask what to do.

Number of agents: one per independent part, launched in parallel in one turn. A small or indivisible task gets 1 agent.
If the task starts with a standalone number that reads as an agent count (`/agent 3 sửa lỗi X`), that is the maximum and not part of the task.

Act as manager: follow the section `Manager và subagent` in the project's `CLAUDE.md` for splitting, prompts, user approval and
checking results. This command covers this task and its follow-up fixes only; the next new task without a command uses no agent.
