#!/usr/bin/env bash
# Pure-C# tests (need mono-mcs). Run from the repository root.
set -e
mcs -out:/tmp/cfgtests.exe Assets/Scripts/Config/AppConfig.cs tests/ConfigTests.cs && mono /tmp/cfgtests.exe
mcs -out:/tmp/maptests.exe tests/stubs/UnityStubs.cs tests/MapperTests.cs Assets/Scripts/Core/HandBoneId.cs \
    Assets/Scripts/Core/ProceduralHand.cs Assets/Scripts/Core/HandGestures.cs Assets/Scripts/MediaPipe/LandmarkMapper.cs && mono /tmp/maptests.exe
