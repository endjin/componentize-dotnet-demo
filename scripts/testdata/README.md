# Test data

`sample.nm4` contains 14 AIS sentences (NMEA 0183 `!AIVDM` lines with tag blocks), taken from the [Ais.Net.Receiver](https://github.com/ais-dotnet/Ais.Net.Receiver) test data. It includes message types 1, 5 (in two parts and in one part), 18, 19, 24 (parts A and B) and 27. The tag blocks (`\s:2573010,c:<unix seconds>*<checksum>\`) are synthetic.

`scripts/smoke-test.sh` replays this file with `scripts/nmea-replay.pl` to test the AIS receiver without the live feed.
