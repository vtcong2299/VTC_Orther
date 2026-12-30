---
name: agent
description: Giao việc cho subagent, theo số user ghi hoặc tự chọn số. Chỉ dùng khi tin nhắn của user có lệnh /agent, ở cuối hoặc đầu ("<việc> /agent", "<việc> /agent 2", "/agent 5 <việc>"); gõ /agent-<số> cũng tính. Không có lệnh thì không dùng.
argument-hint: "[số agent] <việc cần làm>"
---

# <việc> /agent [số]

**Reply to the user in Vietnamese.**

Task: the rest of the user's message around the command. $ARGUMENTS
If the task is empty, use the task just discussed in this conversation; if there is none, ask what to do.

## Number of agents

A number right after `/agent` is the number of agents N, with or without a space after it: `/agent 2 sửa shop`, `/agent 2sửa shop`,
`sửa shop /agent 2`. `/agent-2` means the same. It is not part of the task.

- Ambiguous: if the number could also count something in the task (`/agent 23 panel cần sửa`, `/agent 2 nút bị lệch`), ask one short
  question before launching anything. Do not guess.
- No number: one agent per independent part. A small or indivisible task gets 1 agent.
- N = 1: give the whole task to 1 agent, even if it could be split.
- N > 1: launch N agents in parallel in one turn, each with an independent part. Never more than N.
- Fewer than N independent parts: use fewer and tell the user why in one line; do not invent work to fill the count.

## Manager

Follow the section `Manager và subagent` in the project's `CLAUDE.md` for splitting, prompts, user approval and checking results.
This command covers this task and its follow-up fixes only; the next new task without a command uses no agent.
