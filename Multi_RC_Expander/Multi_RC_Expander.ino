// Multi_RC_Expander.ino - v3.4
// RC serial bus -> 1..12 servo PWM outputs. Arduino Pro Micro, ATmega32U4, 5 V / 16 MHz.
// SRXL2, Graupner SUMD, Multiplex SRXL, Jeti EX Bus, optional Futaba S.BUS / S.BUS2.

#include <Servo.h>
#include <EEPROM.h>
#include <avr/wdt.h>
#include "spm_srxl.h"

// ---- Constants (everything adjustable is set with the app, see SET_CFG) ----
#define MAX_OUTPUTS           12
#define MAX_CHANNELS          20
#define PULSE_MIN_US          850
#define PULSE_MAX_US          2150
#define PULSE_NEUTRAL_US      1500
#define PULSE_DEADBAND_US     2
#define TRIM_MAX_US           200    // centre shift per output, +/-
#define FAILSAFE_HOLD         0      // any other value than these two is a pulse in us
#define FAILSAFE_CENTRE       1
#define TRAVEL_NORMAL         400    // SRXL2 at 100 %: 1100..1900 us
#define TRAVEL_WIDE           500    // SRXL2 at 100 %: 1000..2000 us
#define LINK_TIMEOUT_MS       500    // no channel data for this long = signal lost
#define TEST_TIMEOUT_MS       1000   // test ends if the app stops repeating the command
#define FRAME_GAP_US          1000   // line idle for this long = frame boundary
#define FIRST_DWELL_MS        1500   // first try after power-up or signal loss
#define SCAN_DWELL_115K_MS    400    // SRXL2 needs time for its handshake
#define SCAN_DWELL_OTHER_MS   80
#define SRXL_TICK_MS          50     // SRXL2 handshake interval
#define SBUS_FRAMES_TO_LOCK   3      // S.BUS has no checksum, so ask for several frames

const uint8_t TX_PIN = 1;

// ---- Types (kept above all functions for the Arduino prototype generator) --
struct ExpanderConfig {
  uint8_t  magic[4];
  uint8_t  numChannels;              // 1..12 active outputs
  uint8_t  pins[MAX_OUTPUTS];        // Arduino pin numbers
  uint8_t  channels[MAX_OUTPUTS];    // RC channel, 1..20
  uint8_t  sbusEnabled;              // 1 = also scan for S.BUS (needs the NPN inverter)
  uint16_t srxl2Travel;              // TRAVEL_NORMAL or TRAVEL_WIDE
  uint16_t reverseMask;              // bit 0 = output 1
  int16_t  trimUs[MAX_OUTPUTS];      // centre shift per output
  uint16_t minUs[MAX_OUTPUTS];       // end points on the pin, 0 = standard
  uint16_t maxUs[MAX_OUTPUTS];
  uint16_t failsafeUs[MAX_OUTPUTS];  // FAILSAFE_HOLD, FAILSAFE_CENTRE or a pulse
  uint8_t  checksum;                 // must stay the last member
};

// EEPROM layout of firmware 3.3. Only read, to take over its settings.
struct ConfigV3 {
  uint8_t  magic[4];
  uint8_t  numChannels;
  uint8_t  holdOnFailsafe;
  uint8_t  pins[MAX_OUTPUTS];
  uint8_t  channels[MAX_OUTPUTS];
  uint8_t  sbusEnabled;
  uint16_t srxl2Travel;
  uint16_t reverseMask;
  int16_t  trimUs[MAX_OUTPUTS];
  uint8_t  checksum;
};

// Survives a watchdog restart, see ISR(WDT_vect)
struct RestartMemory {
  uint16_t us[MAX_OUTPUTS];          // 0 = output was silent
  uint16_t check;
};

// Worked out once per configuration, so that a frame needs no division.
struct OutputRange {
  uint16_t lowUs, highUs;            // the pulse never leaves this range
  uint16_t gainLow, gainHigh;        // 256 = 1:1, below and above the centre
};

// EEPROM layout of firmware 3.0 to 3.2. Only read, to take over its settings.
struct ConfigV2 {
  uint8_t magic[4];
  uint8_t numChannels;
  uint8_t holdOnFailsafe;
  uint8_t pins[MAX_OUTPUTS];
  uint8_t channels[MAX_OUTPUTS];
  uint8_t checksum;
};

enum Protocol : uint8_t {
  PROTO_SCANNING = 0,
  PROTO_SRXL2,
  PROTO_JETI_EXBUS,
  PROTO_GRAUPNER_SUMD,
  PROTO_MPX_SRXL,
  PROTO_FUTABA_SBUS
};

enum FrameResult : uint8_t {
  FRAME_BAD,                         // checksum or format wrong
  FRAME_OTHER,                       // valid, but carries no channel data
  FRAME_CHANNELS                     // valid channel or failsafe data
};

struct ScanMode {
  uint32_t baud;
  uint8_t  uartConfig;
};

const ScanMode SCAN_MODES[] = {
  {115200UL, SERIAL_8N1},            // 0: SRXL2, SUMD, Multiplex SRXL
  {125000UL, SERIAL_8N1},            // 1: Jeti EX Bus
  {250000UL, SERIAL_8N1},            // 2: Jeti EX Bus HS
  {100000UL, SERIAL_8E2},            // 3: Futaba S.BUS / S.BUS2, only if enabled
};
const uint8_t SBUS_SCAN_MODE = 3;

// ---- State -----------------------------------------------------------------
const uint8_t CFG_MAGIC[4]    = {'R', 'C', 'E', 0x04};
const uint8_t CFG_MAGIC_V3[4] = {'R', 'C', 'E', 0x03};
const uint8_t CFG_MAGIC_V2[4] = {'R', 'C', 'E', 0x02};
const uint8_t DEFAULT_PINS[MAX_OUTPUTS] = {2, 3, 4, 5, 6, 7, 8, 9, 10, 14, 15, 16};

ExpanderConfig cfg;
OutputRange range[MAX_OUTPUTS];
Servo    servos[MAX_OUTPUTS];
bool     servoAttached[MAX_OUTPUTS];
uint16_t lastWrittenUs[MAX_OUTPUTS];
uint16_t liveChannelUs[MAX_CHANNELS]; // 0 = nothing received yet

Protocol activeProtocol = PROTO_SCANNING;
uint8_t  scanMode = 0;
uint32_t scanStartMs = 0;
uint16_t scanDwellMs = FIRST_DWELL_MS;

uint8_t  rxBuffer[SRXL_MAX_BUFFER_SIZE];
uint8_t  rxIndex = 0;
bool     sbusSkipToGap = false;
uint8_t  sbusGoodFrames = 0;
uint32_t lastByteUs = 0;
uint32_t lastByteMs = 0;
uint32_t lastSrxlTickMs = 0;
uint32_t lastChannelMs = 0;
bool     srxlGotChannels = false;
bool     failsafeActive = false;

bool     testActive = false;         // outputs are moved by the app, not by a receiver
uint32_t lastTestMs = 0;

RestartMemory restartMemory __attribute__((section(".noinit")));
bool     positionsRestored = false;  // restarted, no channel data since

char     usbCmdBuf[400];
uint16_t usbCmdIdx = 0;
bool     usbCmdOverflow = false;

// ---- Watchdog --------------------------------------------------------------
// If loop() hangs for 0.5 s, the chip restarts and the servos go back to their
// last position. The interrupt before the restart stores the positions, so they
// are never used after an ordinary power-up.
const uint8_t WATCHDOG_MODE = _BV(WDIE) | _BV(WDE) | _BV(WDP2) | _BV(WDP0); // 0.5 s
const uint8_t WATCHDOG_BITS = WATCHDOG_MODE | _BV(WDP3) | _BV(WDP1);

// After a watchdog restart the watchdog keeps running with 15 ms. Most bootloaders
// switch it off, but do not rely on that. Runs before setup().
void stopWatchdogEarly() __attribute__((naked, used, section(".init3")));
void stopWatchdogEarly() {
  MCUSR = 0;
  wdt_disable();
}

void detachOutputs();

uint16_t restartCheck() {
  uint16_t sum = 0x5AC3;
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) sum = (sum << 1 | sum >> 15) ^ restartMemory.us[i];
  return sum;
}

ISR(WDT_vect) {
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) {
    restartMemory.us[i] = (servoAttached[i] && !testActive) ? lastWrittenUs[i] : 0;
  }
  restartMemory.check = restartCheck();
  interrupts();
  detachOutputs();                   // finish running pulses, then all pins LOW
  wdt_enable(WDTO_15MS);             // restart now. Should this hang as well, the
  wdt_reset();                       // chip restarts after another 0.5 s.
  while (true) {}
}

// The Arduino core uses the watchdog too: a 120 ms period without the interrupt
// starts the bootloader for an upload. That one must be left to run out.
void feedWatchdog() {
  uint8_t mode = WDTCSR & WATCHDOG_BITS;
  if (mode == WATCHDOG_MODE) {
    wdt_reset();
  } else if (!(mode & _BV(WDE))) {   // not running yet
    noInterrupts();
    wdt_reset();
    WDTCSR = _BV(WDCE) | _BV(WDE);
    WDTCSR = WATCHDOG_MODE;
    interrupts();
  }
}

// ---- Configuration / EEPROM ------------------------------------------------
bool isValidProMicroPin(int p) {
  return (p >= 2 && p <= 10) || (p >= 14 && p <= 16) || (p >= 18 && p <= 21);
}

uint8_t xorChecksum(const void* data, uint8_t len) {
  const uint8_t* raw = (const uint8_t*)data;
  uint8_t cs = 0x5A;
  while (len--) cs ^= *raw++;
  return cs;
}

uint8_t calcConfigChecksum(const ExpanderConfig& c) {
  return xorChecksum(&c, offsetof(ExpanderConfig, checksum));
}

// Everything in range, and no pin used by two active outputs.
bool isConfigUsable(const ExpanderConfig& c) {
  if (c.numChannels < 1 || c.numChannels > MAX_OUTPUTS) return false;
  if (c.sbusEnabled > 1 || (c.reverseMask >> MAX_OUTPUTS) != 0) return false;
  if (c.srxl2Travel != TRAVEL_NORMAL && c.srxl2Travel != TRAVEL_WIDE) return false;
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) {
    if (!isValidProMicroPin(c.pins[i])) return false;
    if (c.channels[i] < 1 || c.channels[i] > MAX_CHANNELS) return false;
    if (c.trimUs[i] < -TRIM_MAX_US || c.trimUs[i] > TRIM_MAX_US) return false;
    uint16_t centre = PULSE_NEUTRAL_US + c.trimUs[i];
    uint16_t lo = c.minUs[i], hi = c.maxUs[i], fs = c.failsafeUs[i];
    if (lo != 0 && (lo < PULSE_MIN_US || lo > centre)) return false;
    if (hi != 0 && (hi > PULSE_MAX_US || hi < centre)) return false;
    if (fs > FAILSAFE_CENTRE && (fs < PULSE_MIN_US || fs > PULSE_MAX_US)) return false;
    if (i >= c.numChannels) continue;
    for (uint8_t j = 0; j < i; j++) {
      if (c.pins[j] == c.pins[i]) return false;
    }
  }
  return true;
}

void setDefaultConfig() {
  cfg.numChannels = 5;
  cfg.sbusEnabled = 0;
  cfg.srxl2Travel = TRAVEL_NORMAL;
  cfg.reverseMask = 0;
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) {
    cfg.pins[i] = DEFAULT_PINS[i];
    cfg.channels[i] = 9 + i;
    cfg.trimUs[i] = 0;
    cfg.minUs[i] = cfg.maxUs[i] = 0;
    cfg.failsafeUs[i] = FAILSAFE_HOLD;
  }
}

void saveConfigToEEPROM() {
  memcpy(cfg.magic, CFG_MAGIC, sizeof(CFG_MAGIC));
  cfg.checksum = calcConfigChecksum(cfg);
  const uint8_t* raw = (const uint8_t*)&cfg;
  for (uint8_t i = 0; i < sizeof(cfg); i++) {
    EEPROM.update(i, raw[i]);        // writes only bytes that changed, 3.4 ms each
    feedWatchdog();
  }
}

// Up to firmware 3.3 there was one failsafe choice for all outputs.
void setFailsafeForAll(ExpanderConfig& c, bool hold) {
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) c.failsafeUs[i] = hold ? FAILSAFE_HOLD : FAILSAFE_CENTRE;
}

bool holdsOnAllOutputs(const ExpanderConfig& c) {
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) if (c.failsafeUs[i] != FAILSAFE_HOLD) return false;
  return true;
}

// Firmware 3.3: everything stays, the end points are new.
bool migrateConfigV3() {
  ConfigV3 old;
  EEPROM.get(0, old);
  if (memcmp(old.magic, CFG_MAGIC_V3, sizeof(CFG_MAGIC_V3)) != 0 ||
      old.checksum != xorChecksum(&old, offsetof(ConfigV3, checksum))) return false;
  setDefaultConfig();
  cfg.numChannels = old.numChannels;
  setFailsafeForAll(cfg, old.holdOnFailsafe);
  memcpy(cfg.pins, old.pins, sizeof(cfg.pins));
  memcpy(cfg.channels, old.channels, sizeof(cfg.channels));
  cfg.sbusEnabled = old.sbusEnabled;
  cfg.srxl2Travel = old.srxl2Travel;
  cfg.reverseMask = old.reverseMask;
  memcpy(cfg.trimUs, old.trimUs, sizeof(cfg.trimUs));
  return isConfigUsable(cfg);
}

// Settings of firmware 3.0 to 3.2: pins, channels and failsafe stay, the rest is new.
bool migrateConfigV2() {
  ConfigV2 old;
  EEPROM.get(0, old);
  if (memcmp(old.magic, CFG_MAGIC_V2, sizeof(CFG_MAGIC_V2)) != 0 ||
      old.checksum != xorChecksum(&old, offsetof(ConfigV2, checksum))) return false;
  setDefaultConfig();
  cfg.numChannels = old.numChannels;
  setFailsafeForAll(cfg, old.holdOnFailsafe);
  memcpy(cfg.pins, old.pins, sizeof(cfg.pins));
  memcpy(cfg.channels, old.channels, sizeof(cfg.channels));
  return isConfigUsable(cfg);
}

// A weak supply at power-up can spoil a read, so try again. Unreadable settings are
// never overwritten here: the factory setting then only applies until the next start.
void loadConfigFromEEPROM() {
  for (uint8_t attempt = 0; attempt < 5; attempt++) {
    if (attempt) delay(10);
    EEPROM.get(0, cfg);
    if (memcmp(cfg.magic, CFG_MAGIC, sizeof(CFG_MAGIC)) == 0 &&
        cfg.checksum == calcConfigChecksum(cfg) && isConfigUsable(cfg)) return;
    if (migrateConfigV3() || migrateConfigV2()) {
      saveConfigToEEPROM();
      return;
    }
  }
  setDefaultConfig();
}

// ---- Servo outputs ---------------------------------------------------------
// End points: full stick (1500 us +/- the servo travel setting) lands exactly on
// minUs or maxUs, and nothing goes beyond. Standard passes the signal through.
uint16_t rangeGain(uint16_t distance) {
  return ((uint32_t)distance * 256 + cfg.srxl2Travel / 2) / cfg.srxl2Travel;
}

void prepareRanges() {
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) {
    uint16_t centre = PULSE_NEUTRAL_US + cfg.trimUs[i];
    uint16_t lo = cfg.minUs[i], hi = cfg.maxUs[i];
    range[i].lowUs    = lo ? lo : PULSE_MIN_US;
    range[i].highUs   = hi ? hi : PULSE_MAX_US;
    range[i].gainLow  = lo ? rangeGain(centre - lo) : 256;
    range[i].gainHigh = hi ? rangeGain(hi - centre) : 256;
  }
}

// Channel value -> pulse on the pin: reverse around 1500 us, scale to the end
// points, shift the centre.
uint16_t outputPulse(uint8_t i, uint16_t channelUs) {
  const OutputRange& r = range[i];
  int d = (int)channelUs - PULSE_NEUTRAL_US;
  if (cfg.reverseMask & (1U << i)) d = -d;
  int us = PULSE_NEUTRAL_US + cfg.trimUs[i];
  if (d < 0) us -= (int)(((uint32_t)(uint16_t)-d * r.gainLow) >> 8);
  else       us += (int)(((uint32_t)(uint16_t)d * r.gainHigh) >> 8);
  return constrain(us, (int)r.lowUs, (int)r.highUs);
}

// An output stays silent until its channel has been received once. That way no
// servo jumps to centre and no ESC sees half throttle at power-up.
void writeOutput(uint8_t i, uint16_t us) {
  if (!servoAttached[i]) {
    servos[i].writeMicroseconds(us); // value first, so the first pulse is right
    servos[i].attach(cfg.pins[i]);
    servos[i].writeMicroseconds(us);
    servoAttached[i] = true;
  } else {
    uint16_t diff = (us > lastWrittenUs[i]) ? us - lastWrittenUs[i] : lastWrittenUs[i] - us;
    if (diff < PULSE_DEADBAND_US) return;
    servos[i].writeMicroseconds(us);
  }
  lastWrittenUs[i] = us;
}

// Servo.detach() leaves the pin as it is. In the middle of a pulse that would be a
// steady 5 V. So let the pulse end first, then stop the output and keep it LOW.
// Uses cfg.pins, so call it before cfg changes.
void detachOutputs() {
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) {
    if (!servoAttached[i]) continue;
    uint32_t start = micros();
    bool stopped = false;
    while (!stopped) {
      bool late = micros() - start > PULSE_MAX_US + 500U;
      noInterrupts();                // no new pulse between check and detach
      if (late || digitalRead(cfg.pins[i]) == LOW) {
        servos[i].detach();
        digitalWrite(cfg.pins[i], LOW);
        stopped = true;
      }
      interrupts();
    }
    servoAttached[i] = false;
  }
}

// Receiver reports failsafe, or the signal has gone: every output holds, moves to
// its centre or to its own failsafe position. Silent outputs stay silent.
void applyFailsafe() {
  if (testActive) return;
  positionsRestored = false;
  failsafeActive = true;
  for (uint8_t i = 0; i < cfg.numChannels; i++) {
    uint16_t us = cfg.failsafeUs[i];
    if (!servoAttached[i] || us == FAILSAFE_HOLD) continue;
    if (us == FAILSAFE_CENTRE) us = PULSE_NEUTRAL_US + cfg.trimUs[i];
    writeOutput(i, constrain(us, range[i].lowUs, range[i].highUs));
  }
}

// After a watchdog restart: same positions as before. If no channel data arrives
// within the usual time, failsafe applies, see serviceReceiver().
void restorePositions() {
  if (restartMemory.check == restartCheck()) {
    for (uint8_t i = 0; i < cfg.numChannels; i++) {
      uint16_t us = restartMemory.us[i];
      if (us < PULSE_MIN_US || us > PULSE_MAX_US) continue;
      writeOutput(i, us);
      positionsRestored = true;
    }
  }
  restartMemory.check = ~restartCheck(); // use them only once
}

// Outputs must be stopped before cfg changes and started with this afterwards.
void startOutputs() {
  prepareRanges();
  for (uint8_t i = 0; i < cfg.numChannels; i++) {
    uint16_t us = liveChannelUs[cfg.channels[i] - 1];
    if (us != 0) writeOutput(i, outputPulse(i, us));
  }
  if (failsafeActive) applyFailsafe();
}

void writeChannelPulse(uint8_t chZeroBased, int us) {
  if (chZeroBased >= MAX_CHANNELS) return;
  if (testActive) stopTest();        // a real signal always wins
  failsafeActive = positionsRestored = false;
  us = constrain(us, PULSE_MIN_US, PULSE_MAX_US);
  liveChannelUs[chZeroBased] = (uint16_t)us;
  for (uint8_t i = 0; i < cfg.numChannels; i++) {
    if (cfg.channels[i] == chZeroBased + 1) writeOutput(i, outputPulse(i, (uint16_t)us));
  }
}

// ---- Output test without a receiver ----------------------------------------
void startTest() {
  detachOutputs();
  memset(liveChannelUs, 0, sizeof(liveChannelUs)); // old values must not come back later
  failsafeActive = positionsRestored = false;
  testActive = true;
}

void stopTest() {
  if (!testActive) return;
  detachOutputs();
  testActive = false;
}

void serviceTest() {
  if (testActive && millis() - lastTestMs > TEST_TIMEOUT_MS) stopTest();
}

const __FlashStringHelper* getProtocolName() {
  switch (activeProtocol) {
    case PROTO_SRXL2:         return F("SRXL2");
    case PROTO_JETI_EXBUS:    return F("JETI_EXBUS");
    case PROTO_GRAUPNER_SUMD: return F("GRAUPNER_SUMD");
    case PROTO_MPX_SRXL:      return F("MPX_SRXL");
    case PROTO_FUTABA_SBUS:   return F("FUTABA_SBUS");
    default:                  return F("SCANNING");
  }
}

// ---- Checksums -------------------------------------------------------------
uint16_t crc16Ccitt(const uint8_t* data, uint8_t len) { // MSB first (SUMD, Multiplex)
  uint16_t crc = 0;
  while (len--) {
    crc ^= (uint16_t)(*data++) << 8;
    for (uint8_t b = 0; b < 8; b++) crc = (crc & 0x8000) ? (crc << 1) ^ 0x1021 : crc << 1;
  }
  return crc;
}

uint16_t crc16Jeti(const uint8_t* data, uint8_t len) {  // LSB first (EX Bus)
  uint16_t crc = 0;
  while (len--) {
    crc ^= *data++;
    for (uint8_t b = 0; b < 8; b++) crc = (crc & 1) ? (crc >> 1) ^ 0x8408 : crc >> 1;
  }
  return crc;
}

uint16_t be16(const uint8_t* p) { return ((uint16_t)p[0] << 8) | p[1]; }
uint16_t le16(const uint8_t* p) { return ((uint16_t)p[1] << 8) | p[0]; }

// ---- UART and SRXL2 library glue -------------------------------------------
// Listen only: the transmitter is off and TX0 floats, so the bus is not driven.
void openUart(uint32_t baud, uint8_t config) {
  Serial1.end();
  pinMode(TX_PIN, INPUT);
  Serial1.begin(baud, config);
  UCSR1B &= ~_BV(TXEN1);
}

extern "C" void uartSetBaud(uint8_t uart, uint32_t baudRate) {
  (void)uart;
  openUart(baudRate, SERIAL_8N1);
}

// Half duplex: the receiver is off while we talk, so we never read our own echo.
extern "C" void uartTransmit(uint8_t uart, uint8_t* pBuffer, uint8_t length) {
  (void)uart;
  UCSR1B = (UCSR1B & ~_BV(RXEN1)) | _BV(TXEN1);
  Serial1.write(pBuffer, length);
  Serial1.flush();                   // wait until the last stop bit is out
  UCSR1B = (UCSR1B & ~_BV(TXEN1)) | _BV(RXEN1);
}

// values[] is packed: it holds only the channels whose mask bit is set.
extern "C" void userProvidedReceivedChannelData(SrxlChannelData* pChannelData, bool isFailsafe) {
  srxlGotChannels = true;
  if (isFailsafe) {
    applyFailsafe();
    return;
  }
  uint8_t packedIdx = 0;
  for (uint8_t ch = 0; ch < MAX_CHANNELS; ch++) {
    if (!(pChannelData->mask & (1UL << ch))) continue;
    long v = (long)pChannelData->values[packedIdx++] - 32768L;
    writeChannelPulse(ch, (int)(PULSE_NEUTRAL_US + v * (long)cfg.srxl2Travel / 21856L));
  }
}

// ---- Frame parsers ---------------------------------------------------------
FrameResult parseSrxl2(uint8_t* buf, uint8_t len) {
  srxlGotChannels = false;
  if (!srxlParsePacket(0, buf, len)) return FRAME_BAD; // also sends handshake/telemetry replies
  return srxlGotChannels ? FRAME_CHANNELS : FRAME_OTHER;
}

FrameResult parseJetiExBus(const uint8_t* buf, uint8_t len) {
  if (crc16Jeti(buf, len - 2) != le16(&buf[len - 2])) return FRAME_BAD;
  if (buf[0] != 0x3E || buf[4] != 0x31) return FRAME_OTHER;   // telemetry or menu request
  if (buf[5] > len - 8) return FRAME_BAD;
  uint8_t n = min(buf[5] / 2, MAX_CHANNELS);
  for (uint8_t ch = 0; ch < n; ch++) writeChannelPulse(ch, le16(&buf[6 + ch * 2]) / 8);
  return FRAME_CHANNELS;
}

FrameResult parseGraupnerSumd(const uint8_t* buf, uint8_t len) {
  if (crc16Ccitt(buf, len - 2) != be16(&buf[len - 2])) return FRAME_BAD;
  if (buf[1] == 0x81) {
    applyFailsafe();
    return FRAME_CHANNELS;
  }
  uint8_t n = min(buf[2], MAX_CHANNELS);
  for (uint8_t ch = 0; ch < n; ch++) writeChannelPulse(ch, be16(&buf[3 + ch * 2]) / 8);
  return FRAME_CHANNELS;
}

// 12-bit value: 0x000 = 800 us, 0x800 = 1500 us, 0xFFF = 2200 us
FrameResult parseMpxSrxl(const uint8_t* buf, uint8_t len) {
  if (crc16Ccitt(buf, len - 2) != be16(&buf[len - 2])) return FRAME_BAD;
  uint8_t n = (len - 3) / 2;
  for (uint8_t ch = 0; ch < n; ch++) {
    long v = (long)(be16(&buf[1 + ch * 2]) & 0x0FFF) - 2048L;
    writeChannelPulse(ch, (int)(PULSE_NEUTRAL_US + v * 700L / 2048L));
  }
  return FRAME_CHANNELS;
}

FrameResult parseFutabaSbus(const uint8_t* buf) {
  // End byte: 0x00 = S.BUS, 0x04 / 0x14 / 0x24 / 0x34 = S.BUS2
  if (buf[24] != 0x00 && (buf[24] & 0xCF) != 0x04) {
    sbusGoodFrames = 0;
    return FRAME_BAD;
  }
  if (activeProtocol == PROTO_SCANNING && ++sbusGoodFrames < SBUS_FRAMES_TO_LOCK) return FRAME_OTHER;

  uint8_t flags = buf[23];
  if (flags & 0x08) {                // bit 3 = failsafe active
    applyFailsafe();
    return FRAME_CHANNELS;
  }
  // 16 channels x 11 bit, LSB first, in bytes 1..22
  uint32_t bits = 0;
  uint8_t  nBits = 0, ch = 0;
  for (uint8_t i = 1; i <= 22; i++) {
    bits |= (uint32_t)buf[i] << nBits;
    nBits += 8;
    if (nBits >= 11) {
      writeChannelPulse(ch++, (int)((bits & 0x07FF) * 5 / 8) + 880); // 1024 = 1520 us
      bits >>= 11;
      nBits -= 11;
    }
  }
  writeChannelPulse(16, (flags & 0x01) ? 2000 : 1000);
  writeChannelPulse(17, (flags & 0x02) ? 2000 : 1000);
  return FRAME_CHANNELS;
}

// ---- Framing ---------------------------------------------------------------
// Length of the frame that starts at rxBuffer[0].
// 0 = need more bytes, -1 = no valid frame can start here.
int8_t expectedFrameLength() {
  uint8_t b0 = rxBuffer[0], b1 = rxBuffer[1], b2 = rxBuffer[2];
  uint32_t baud = SCAN_MODES[scanMode].baud;

  if (baud == 115200UL) {
    switch (b0) {
      case 0xA1: return 27;          // Multiplex SRXL v1, 12 channels
      case 0xA2: return 35;          // Multiplex SRXL v2, 16 channels
      case 0xA6:                     // Spektrum SRXL2
        if (rxIndex < 3) return 0;
        return (b2 >= 5 && b2 <= SRXL_MAX_BUFFER_SIZE) ? b2 : -1;
      case 0xA8:                     // Graupner SUMD
        if (rxIndex < 3) return 0;
        return ((b1 == 0x01 || b1 == 0x81) && b2 >= 2 && b2 <= 32) ? 5 + 2 * b2 : -1;
      default: return -1;
    }
  }
  if (baud == 100000UL) return (b0 == 0x0F) ? 25 : -1;
  if (b0 != 0x3E && b0 != 0x3D) return -1; // Jeti EX Bus
  if (rxIndex < 3) return 0;
  return ((b1 == 0x01 || b1 == 0x03) && b2 >= 8 && b2 <= sizeof(rxBuffer)) ? b2 : -1;
}

FrameResult parseFrame(uint8_t len, Protocol& proto) {
  switch (rxBuffer[0]) {
    case 0xA6: proto = PROTO_SRXL2;         return parseSrxl2(rxBuffer, len);
    case 0xA8: proto = PROTO_GRAUPNER_SUMD; return parseGraupnerSumd(rxBuffer, len);
    case 0xA1:
    case 0xA2: proto = PROTO_MPX_SRXL;      return parseMpxSrxl(rxBuffer, len);
    case 0x0F: proto = PROTO_FUTABA_SBUS;   return parseFutabaSbus(rxBuffer);
    default:   proto = PROTO_JETI_EXBUS;    return parseJetiExBus(rxBuffer, len);
  }
}

void dropBytes(uint8_t n) {
  rxIndex -= n;
  memmove(rxBuffer, rxBuffer + n, rxIndex);
}

void processRxBuffer() {
  while (rxIndex > 0) {
    int8_t need = expectedFrameLength();
    if (need == 0 || (need > 0 && rxIndex < need)) return; // frame not complete yet

    Protocol proto = PROTO_SCANNING;
    FrameResult result = (need < 0) ? FRAME_BAD : parseFrame((uint8_t)need, proto);
    if (result == FRAME_BAD) {
      if (scanMode == SBUS_SCAN_MODE) { // no checksum: resync on the pause only
        rxIndex = 0;
        sbusSkipToGap = true;
        return;
      }
      dropBytes(1);                  // look for the next possible start byte
      continue;
    }

    dropBytes((uint8_t)need);
    scanStartMs = millis();          // something valid is here, so stay on this mode
    if (result == FRAME_CHANNELS) {
      activeProtocol = proto;
      lastChannelMs = millis();
    }
  }
}

// ---- Scanner ---------------------------------------------------------------
void startScanMode(uint8_t mode, uint16_t dwellMs) {
  scanMode = mode;
  scanDwellMs = dwellMs;
  scanStartMs = lastByteMs = lastSrxlTickMs = millis();
  rxIndex = 0;
  sbusSkipToGap = false;
  sbusGoodFrames = 0;
  openUart(SCAN_MODES[mode].baud, SCAN_MODES[mode].uartConfig);
  if (mode == 0) srxlInitBus(0, 1, SRXL_SUPPORTED_BAUD_RATES);
}

void serviceReceiver() {
  if (Serial1.available()) {
    while (Serial1.available()) {
      uint8_t b = Serial1.read();
      lastByteUs = micros();
      lastByteMs = millis();
      if (sbusSkipToGap) continue;
      if (rxIndex >= sizeof(rxBuffer)) rxIndex = 0; // cannot happen, but never overflow
      rxBuffer[rxIndex++] = b;
      processRxBuffer();
    }
  } else if ((rxIndex > 0 || sbusSkipToGap) && micros() - lastByteUs > FRAME_GAP_US) {
    rxIndex = 0;                     // pause on the line: the next byte starts a frame
    sbusSkipToGap = false;
  }

  uint32_t now = millis();

  // The SRXL2 state machine counts idle time. It announces us to the receiver
  // every 50 ms, but only on a silent line and never next to another protocol.
  if (scanMode == 0 && (activeProtocol == PROTO_SCANNING || activeProtocol == PROTO_SRXL2) &&
      now - lastByteMs >= SRXL_TICK_MS && now - lastSrxlTickMs >= SRXL_TICK_MS) {
    lastSrxlTickMs = now;
    srxlRun(0, SRXL_TICK_MS);
  }

  if (activeProtocol != PROTO_SCANNING) {
    if (now - lastChannelMs > LINK_TIMEOUT_MS) {
      activeProtocol = PROTO_SCANNING;
      applyFailsafe();
      startScanMode(scanMode, FIRST_DWELL_MS); // most likely the same receiver returns
    }
  } else if (positionsRestored && now > LINK_TIMEOUT_MS) {
    applyFailsafe();
  } else if (now - scanStartMs > scanDwellMs) {
    uint8_t next = (scanMode + 1) % (cfg.sbusEnabled ? SBUS_SCAN_MODE + 1 : SBUS_SCAN_MODE);
    startScanMode(next, next == 0 ? SCAN_DWELL_115K_MS : SCAN_DWELL_OTHER_MS);
  }
}

// ---- USB command line (115200 baud, one command per line) ------------------
// Same command set as RC_Expander_Configurator.exe.
// PING      -> PONG|RCE_V3.4
// GET_CFG   -> CFG|count|hold|protocol|pin:ch,...|travel|sbus|reverse:trim,...|min:max:failsafe,...
// SET_CFG|count|hold|pin:ch,...[|travel|sbus|reverse:trim,...[|min:max:failsafe,...]]
//           -> OK|SAVED or ERR|reason. Fields left out (older apps) keep their
//              settings. hold counts only without the last field: 1 = all outputs
//              hold, 0 = all outputs move to centre.
// GET_LIVE  -> LIVE|protocol|us1,...,us20|state   channels, 0 = not received
//              state: 0 = normal, 1 = failsafe, 2 = test
// TEST|us1,...,us12 -> OK|TEST or ERR|SIGNAL. Moves outputs without a receiver,
//              0 = leave alone. Ends after 1 s without repeat, or with TEST|OFF.
// RESET_DEF -> OK|SAVED
// GET_CFG always lists 12 outputs. travel: 400 or 500, trim: -200..200 us,
// min/max: 0 = standard, failsafe: 0 = hold, 1 = centre, else a pulse in us.
void sendConfigResponse() {
  Serial.print(F("CFG|"));
  Serial.print(cfg.numChannels);
  Serial.print('|');
  Serial.print(holdsOnAllOutputs(cfg) ? 1 : 0);
  Serial.print('|');
  Serial.print(getProtocolName());
  Serial.print('|');
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) {
    if (i) Serial.print(',');
    Serial.print(cfg.pins[i]);
    Serial.print(':');
    Serial.print(cfg.channels[i]);
  }
  Serial.print('|');
  Serial.print(cfg.srxl2Travel);
  Serial.print('|');
  Serial.print(cfg.sbusEnabled);
  Serial.print('|');
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) {
    if (i) Serial.print(',');
    Serial.print((cfg.reverseMask >> i) & 1);
    Serial.print(':');
    Serial.print(cfg.trimUs[i]);
  }
  Serial.print('|');
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) {
    if (i) Serial.print(',');
    Serial.print(cfg.minUs[i]);
    Serial.print(':');
    Serial.print(cfg.maxUs[i]);
    Serial.print(':');
    Serial.print(cfg.failsafeUs[i]);
  }
  Serial.println();
}

void sendLiveResponse() {
  Serial.print(F("LIVE|"));
  Serial.print(getProtocolName());
  Serial.print('|');
  for (uint8_t ch = 0; ch < MAX_CHANNELS; ch++) {
    if (ch) Serial.print(',');
    Serial.print(liveChannelUs[ch]);
  }
  Serial.print('|');
  Serial.println(testActive ? 2 : failsafeActive ? 1 : 0);
}

void activateAndSaveConfig(const ExpanderConfig& newCfg) {
  detachOutputs();
  cfg = newCfg;
  startOutputs();                    // first the servos, writing the EEPROM takes a while
  saveConfigToEEPROM();
  if (scanMode == SBUS_SCAN_MODE && !cfg.sbusEnabled) { // S.BUS was just switched off
    applyFailsafe();
    activeProtocol = PROTO_SCANNING;
    startScanMode(0, FIRST_DWELL_MS);
  }
  Serial.println(F("OK|SAVED"));
}

// Whole text must be a number from lo to hi.
bool parseNumber(const char* text, int lo, int hi, int& value) {
  char* end;
  long v = strtol(text, &end, 10);
  if (end == text || *end != '\0' || v < lo || v > hi) return false;
  value = (int)v;
  return true;
}

// Checks the whole command. Returns NULL if newCfg is complete, else the error.
const __FlashStringHelper* parseConfig(char* args, ExpanderConfig& newCfg) {
  char* tokCount  = strtok(args, "|");
  char* tokHold   = strtok(NULL, "|");
  char* tokMap    = strtok(NULL, "|");
  char* tokTravel = strtok(NULL, "|");
  char* tokSbus   = strtok(NULL, "|");
  char* tokExtra  = strtok(NULL, "|");
  char* tokLimits = strtok(NULL, "|");
  int a, b;
  if (!tokCount || !tokHold || !tokMap) return F("ERR|FORMAT");
  if (tokTravel && !tokExtra) return F("ERR|FORMAT"); // all three fields or none
  if (strtok(NULL, "|")) return F("ERR|FORMAT");

  if (!parseNumber(tokCount, 1, MAX_OUTPUTS, a)) return F("ERR|COUNT");
  newCfg.numChannels = a;
  if (!parseNumber(tokHold, 0, 1, a)) return F("ERR|FORMAT");
  if (!tokLimits && a != (int)holdsOnAllOutputs(newCfg)) setFailsafeForAll(newCfg, a);

  uint8_t idx = 0;
  for (char* pair = strtok(tokMap, ","); pair != NULL; pair = strtok(NULL, ",")) {
    char* colon = strchr(pair, ':');
    if (!colon || idx >= MAX_OUTPUTS) return F("ERR|PAIR");
    *colon = '\0';
    if (!parseNumber(pair, 0, 99, a) || !isValidProMicroPin(a)) return F("ERR|PIN");
    if (!parseNumber(colon + 1, 1, MAX_CHANNELS, b)) return F("ERR|CHANNEL");
    newCfg.pins[idx] = a;
    newCfg.channels[idx] = b;
    idx++;
  }
  if (idx < newCfg.numChannels) return F("ERR|PAIR");

  if (tokTravel) {
    if (!parseNumber(tokTravel, TRAVEL_NORMAL, TRAVEL_WIDE, a) ||
        (a != TRAVEL_NORMAL && a != TRAVEL_WIDE)) return F("ERR|TRAVEL");
    newCfg.srxl2Travel = a;
    if (!parseNumber(tokSbus, 0, 1, a)) return F("ERR|SBUS");
    newCfg.sbusEnabled = a;

    newCfg.reverseMask = 0;
    idx = 0;
    for (char* pair = strtok(tokExtra, ","); pair != NULL; pair = strtok(NULL, ",")) {
      char* colon = strchr(pair, ':');
      if (!colon || idx >= MAX_OUTPUTS) return F("ERR|PAIR");
      *colon = '\0';
      if (!parseNumber(pair, 0, 1, a)) return F("ERR|REVERSE");
      if (!parseNumber(colon + 1, -TRIM_MAX_US, TRIM_MAX_US, b)) return F("ERR|TRIM");
      if (a) newCfg.reverseMask |= 1U << idx;
      newCfg.trimUs[idx] = b;
      idx++;
    }
    if (idx != MAX_OUTPUTS) return F("ERR|PAIR");
  }

  if (tokLimits) {
    idx = 0;
    for (char* item = strtok(tokLimits, ","); item != NULL; item = strtok(NULL, ",")) {
      char* second = strchr(item, ':');
      char* third  = second ? strchr(second + 1, ':') : NULL;
      if (!third || idx >= MAX_OUTPUTS) return F("ERR|PAIR");
      *second++ = '\0';
      *third++  = '\0';
      if (!parseNumber(item, 0, PULSE_MAX_US, a) || !parseNumber(second, 0, PULSE_MAX_US, b)) return F("ERR|LIMIT");
      newCfg.minUs[idx] = a;
      newCfg.maxUs[idx] = b;
      if (!parseNumber(third, 0, PULSE_MAX_US, a)) return F("ERR|FAILSAFE");
      newCfg.failsafeUs[idx] = a;
      idx++;
    }
    if (idx != MAX_OUTPUTS) return F("ERR|PAIR");
  }
  if (isConfigUsable(newCfg)) return NULL;
  for (uint8_t i = 1; i < newCfg.numChannels; i++) {
    for (uint8_t j = 0; j < i; j++) if (newCfg.pins[i] == newCfg.pins[j]) return F("ERR|DUPLICATE_PIN");
  }
  return F("ERR|LIMIT");              // end point on the wrong side of the centre, or out of range
}

void handleSetConfigCommand(char* args) {
  ExpanderConfig newCfg = cfg;       // change nothing until everything is checked
  const __FlashStringHelper* error = parseConfig(args, newCfg);
  if (error) Serial.println(error);
  else activateAndSaveConfig(newCfg);
}

void handleTestCommand(char* args) {
  if (strcmp(args, "OFF") == 0) {
    stopTest();
    Serial.println(F("OK|TEST"));
    return;
  }
  int us[MAX_OUTPUTS];
  uint8_t n = 0;
  for (char* t = strtok(args, ","); t != NULL; t = strtok(NULL, ",")) {
    if (n >= MAX_OUTPUTS || !parseNumber(t, 0, PULSE_MAX_US, us[n]) || (us[n] != 0 && us[n] < PULSE_MIN_US)) {
      Serial.println(F("ERR|FORMAT"));
      return;
    }
    n++;
  }
  if (n != MAX_OUTPUTS) {
    Serial.println(F("ERR|FORMAT"));
    return;
  }
  if (activeProtocol != PROTO_SCANNING) { // never against a connected receiver
    stopTest();
    Serial.println(F("ERR|SIGNAL"));
    return;
  }
  if (!testActive) startTest();
  lastTestMs = millis();
  for (uint8_t i = 0; i < cfg.numChannels; i++) if (us[i] != 0) writeOutput(i, us[i]);
  Serial.println(F("OK|TEST"));
}

void handleUsbCommand(char* line) {
  if (strcmp(line, "PING") == 0) {
    Serial.println(F("PONG|RCE_V3.4"));
  } else if (strcmp(line, "GET_CFG") == 0) {
    sendConfigResponse();
  } else if (strncmp(line, "SET_CFG|", 8) == 0) {
    handleSetConfigCommand(line + 8);
  } else if (strcmp(line, "GET_LIVE") == 0) {
    sendLiveResponse();
  } else if (strncmp(line, "TEST|", 5) == 0) {
    handleTestCommand(line + 5);
  } else if (strcmp(line, "RESET_DEF") == 0) {
    applyDefaults();
  } else {
    Serial.println(F("ERR|UNKNOWN"));
  }
}

void applyDefaults() {
  ExpanderConfig old = cfg;
  setDefaultConfig();
  ExpanderConfig fresh = cfg;
  cfg = old;
  activateAndSaveConfig(fresh);
}

void serviceUsb() {
  while (Serial.available()) {
    char c = Serial.read();
    if (c == '\r' || c == '\n') {
      usbCmdBuf[usbCmdIdx] = '\0';
      if (usbCmdOverflow) Serial.println(F("ERR|LENGTH"));
      else if (usbCmdIdx > 0) handleUsbCommand(usbCmdBuf);
      usbCmdIdx = 0;
      usbCmdOverflow = false;
    } else if (usbCmdIdx < sizeof(usbCmdBuf) - 1) {
      usbCmdBuf[usbCmdIdx++] = c;
    } else {
      usbCmdOverflow = true;
    }
  }
}

// ---- Arduino entry points --------------------------------------------------
void setup() {
  Serial.begin(115200);              // never wait for the PC: the model must start without it
  loadConfigFromEEPROM();
  prepareRanges();
  restorePositions();
  srxlInitDevice(SRXL_DEVICE_ID, SRXL_DEVICE_PRIORITY, SRXL_DEVICE_INFO, 0x52434531UL);
  startScanMode(0, FIRST_DWELL_MS);
}

void loop() {
  feedWatchdog();
  serviceReceiver();
  serviceUsb();
  serviceTest();
}
