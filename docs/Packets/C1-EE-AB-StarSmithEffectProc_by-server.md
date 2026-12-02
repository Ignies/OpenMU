# C1 EE AB - StarSmithEffectProc (by server)

## Is sent when

A worn constellation effect fired on a hit or an event (StarSmithing/Readme.md, PR 7b-2): to the wearer and the players who see the wearer, a few number-only kinds to the wearer alone.

## Causes the following actions on the client side

The client plays the effect's visuals and sounds and shows its number.

## Structure

| Index | Length | Data Type | Value | Description |
|-------|--------|-----------|-------|-------------|
| 0 | 1 |   Byte   | 0xC1  | [Packet type](PacketTypes.md) |
| 1 | 1 |    Byte   |   18   | Packet header - length of the packet |
| 2 | 1 |    Byte   | 0xEE  | Packet header - packet type identifier |
| 3 | 1 |    Byte   | 0xAB  | Packet header - sub packet type identifier |
| 4 | 1 | Byte |  | Kind; The effect kind, the catalogue number. |
| 5 | 1 | Byte |  | Count; Stacks, foes or 0, by kind. |
| 6 | 2 | ShortLittleEndian |  | SourceId; The wearer's object id. |
| 8 | 2 | ShortLittleEndian |  | TargetId; The other object's id; 0xFFFF none. |
| 10 | 4 | IntegerLittleEndian |  | Value; The value, by kind (damage, healing, percent x100, a skill or effect number). |
| 14 | 1 | Byte |  | X; The x of the kind's point. |
| 15 | 1 | Byte |  | Y; The y of the kind's point. |
| 16 | 2 | ShortLittleEndian |  | DurationMs; The duration in ms; 0 none. |