# Start Twelve Chimes in Claude Code

## 1. Install (once)
1. Install Unity Hub: https://unity.com/download
2. In Unity Hub -> Installs -> Install Editor -> Unity 6.3 LTS.
   Add module: "Mac Build Support" (and "Windows Build Support (Mono)" for Steam later).
3. Install Claude Code in Terminal:  npm install -g @anthropic-ai/claude-code

## 2. Create the Unity project
Unity Hub -> New project -> template "Universal 3D" ->
Project name: TwelveChimes -> Location: your ARCHA folder -> Create.
Close Unity once it opens (Claude Code will add files; Unity reloads them).

## 3. Open Claude Code
In Terminal:
    cd ~/ARCHA
    claude

## 4. Paste this as your first message
Read CLAUDE.md. We are in Phase 1. Start with step 1 (MomiqController) and
step 3 (input actions), create the folder structure under
TwelveChimes/Assets/_Project/, then give me exact Unity Editor steps to test it.
