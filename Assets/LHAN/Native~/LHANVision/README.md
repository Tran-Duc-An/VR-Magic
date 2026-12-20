# LHAN Vision bridge

`build.sh` builds the macOS `lhan-vision` helper with the system Swift compiler.
It sends LHT1 hand, face, eye, and head packets over loopback UDP and accepts
LHC1 control packets. The default source is the built-in/front camera; pass
`--video <path> --loop` to replay a local movie. The helper exits after ten
seconds without a Ping, or immediately on Quit.

Ports default to data `5070`, control `5071`, and preview `5072`; override them
with `--port`, `--control`, and `--preview`.
