# Security

Please report security problems privately, through **Security > Report a vulnerability** on the repository page, and not in a public issue. Include the version from Settings > About and the steps to reproduce.

Only the latest release receives fixes.

The updater only accepts installers from this repository's releases and runs them only if their SHA-256 checksum matches the one the GitHub API reports. This catches damaged or swapped downloads. The installer is not code-signed, so it does not protect against a compromised GitHub account.

Scenes are GLSL code that runs on your graphics card. They cannot read files or use the network, but a badly written scene can overload the graphics driver. Read scenes from strangers before you use them.
