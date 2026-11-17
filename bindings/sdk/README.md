# SDK declarations for parsing

The generator parses on Linux. The Apple and Windows headers that Skia's platform APIs include are replaced here by the
declarations those APIs use: opaque handle types, the enums of their fields, and the COM reference-counting methods. The
thunks compile against the real SDKs on each platform.
