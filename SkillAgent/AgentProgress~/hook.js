// Hook SessionStart và SubagentStart của Claude Code: ghi nhận phiên, bật server, nhắc agent báo số bước.
const fs = require('fs'), path = require('path'), { spawn } = require('child_process');

const GUIDE = 'The user watches a progress bar for this task. Plan the work as N steps (N from 3 to 8). Start your first message with a line `[0/N]`. '
  + 'Each time k steps are complete, start a line with `[k/N]` in the text of the same message as your next tool call. '
  + 'Never use a separate turn or a tool call only for this, and do not mention it in the final report.';
const SKIP = ['web-fetch', 'statusline-setup'];   // agent quá ngắn, nhắc chỉ tốn token

let input = '';
process.stdin.on('data', d => input += d).on('end', () => {
  try { run(JSON.parse(input)); } catch { /* hook lỗi thì không được chặn Claude */ }
});

// xử lý một sự kiện hook
function run(e) {
  if (e.transcript_path && /^[\w-]+$/.test(e.session_id || '')) {
    const dir = path.join(__dirname, 'sessions'), f = path.join(dir, e.session_id + '.json');
    let since = Date.now(); try { since = JSON.parse(fs.readFileSync(f, 'utf8')).since || since; } catch { }
    fs.mkdirSync(dir, { recursive: true });
    fs.writeFileSync(f, JSON.stringify({ transcript: e.transcript_path, since }));
  }
  spawn(process.execPath, [path.join(__dirname, 'server.js')], { cwd: __dirname, detached: true, stdio: 'ignore', windowsHide: true }).unref();
  // Swttch cập nhật sẽ bung ra thư mục mới, nên mỗi lần mở phiên lại gắn thanh bar nếu thiếu
  if (e.hook_event_name === 'SessionStart') require('./install.js').patchChat();
  if (e.hook_event_name === 'SubagentStart' && !SKIP.includes(e.agent_type))
    process.stdout.write(JSON.stringify({ hookSpecificOutput: { hookEventName: 'SubagentStart', additionalContext: GUIDE } }));
}
