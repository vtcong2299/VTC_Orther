---
name: agent
description: Giao việc cho subagent, tự chọn số agent theo số phần độc lập. Chỉ dùng khi tin nhắn của user có lệnh /agent không kèm số, thường ở cuối ("<việc> /agent"). Không có lệnh thì không dùng.
argument-hint: "<việc cần làm>"
---

# <việc> /agent

**Reply to the user in Vietnamese.**

Task: the rest of the user's message around the command. $ARGUMENTS
If the task is empty, use the task just discussed in this conversation; if there is none, ask what to do.

Number of agents: one per independent part, launched in parallel in one turn. A small or indivisible task gets 1 agent.

Act as manager: follow the section `Manager và subagent` in the project's `CLAUDE.md` for splitting, prompts, user approval and
checking results. This command covers this task and its follow-up fixes only; the next new task without a command uses no agent.
