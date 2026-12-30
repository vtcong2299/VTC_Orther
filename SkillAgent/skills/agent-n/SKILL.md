---
name: agent-n
description: Giao việc cho đúng số subagent user ghi. Chỉ dùng khi tin nhắn của user có lệnh /agent-<số>, thường ở cuối ("<việc> /agent-2", "<việc> /agent-5"). Số nào cũng được. Không có lệnh thì không dùng.
argument-hint: "<số agent> <việc cần làm>"
---

# <việc> /agent-<số>

**Reply to the user in Vietnamese.**

Task: the rest of the user's message around the command. $ARGUMENTS
If the task is empty, use the task just discussed in this conversation; if there is none, ask what to do.

Number of agents: N, the number after `/agent-` (`/agent-4` is 4). If no number was given, ask for it.

- N = 1: give the whole task to 1 agent, even if it could be split.
- N > 1: launch N agents in parallel in one turn, each with an independent part. Never more than N.
- Fewer than N independent parts: use fewer and tell the user why in one line; do not invent work to fill the count.

Act as manager: follow the section `Manager và subagent` in the project's `CLAUDE.md` for splitting, prompts, user approval and
checking results. This command covers this task and its follow-up fixes only; the next new task without a command uses no agent.
