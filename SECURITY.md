# Security and privacy

Do not post credentials, private paths, recordings, databases or conversation transcripts to an issue. Use private vulnerability reporting when available. Include the affected version and minimal synthetic reproduction.

Offline mode does not send conversations to a model. When a provider is chosen, requests may contain the current message, the most recent 12 messages for that channel, persona, nickname and explicit memory. Cloud endpoints require HTTPS. Loopback may use HTTP. Redirects are disabled. Keys are stored through the Windows Credential Manager and are scoped to the endpoint. To remove one, select its exact address and delete the credential before uninstalling.

The optional CPU service binds to loopback and uses a temporary session credential. The pinned downloads are checked before launch. It closes on normal exit or provider change. A forced process termination is outside the tested shutdown path.

Model responses are never parsed as executable commands. An explicit user command can search filenames under an authorized directory, open a named allowlisted target after confirmation, or request a confirmed volume change. Do not bind untrusted executable files. No automatic clipboard, browser history, screen content, camera or microphone monitoring. Fullscreen detection checks window bounds. The music feature reads session metadata and artwork. Speech input requires opt-in and a pressed button.

SQLite data and exported notes are readable by programs running as the current user. Base64 in the export only encodes line breaks. Clearing history removes local chat, nickname and preferences, not copies held by a provider. Normal uninstall preserves personal data. The optional model directory may be removed independently after quitting.

The source tree, Windows installer and portable archive should never contain a live SQLite file, QA session directory, API key, model package, personal path or private Git identity. Verify the complete Git history, inspect the archive allowlist and test on a separate account before signing a production release.
