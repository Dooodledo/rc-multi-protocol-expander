// Multi_RC_Expander.ino - v3.3
// RC serial bus -> 1..12 servo PWM outputs. Arduino Pro Micro, ATmega32U4, 5 V / 16 MHz.
// SRXL2, Graupner SUMD, Multiplex SRXL, Jeti EX Bus, optional Futaba S.BUS / S.BUS2.

#include <Servo.h>
#include <EEPROM.h>
#include "spm_srxl.h"

// ---- Constants (everything adjustable is set with the app, see SET_CFG) ----
#define MAX_OUTPUTS           12
#define MAX_CHANNELS          20
#define PULSE_MIN_US          850
#define PULSE_MAX_US          2150
#define PULSE_NEUTRAL_US      1500
#define PULSE_DEADBAND_US     2
#define TRIM_MAX_US           200    // centre shift per output, +/-
#define TRAVEL_NORMAL         400    // SRXL2 at 100 %: 1100..1900 us
#define TRAVEL_WIDE           500    // SRXL2 at 100 %: 1000..2000 us
#define LINK_TIMEOUT_MS       500    // no channel data for this long = signal lost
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
  uint8_t  holdOnFailsafe;           // 1 = hold last pulse, 0 = go to 1500 us
  uint8_t  pins[MAX_OUTPUTS];        // Arduino pin numbers
  uint8_t  channels[MAX_OUTPUTS];    // RC channel, 1..20
  uint8_t  sbusEnabled;              // 1 = also scan for S.BUS (needs the NPN inverter)
  uint16_t srxl2Travel;              // TRAVEL_NORMAL or TRAVEL_WIDE
  uint16_t reverseMask;              // bit 0 = output 1
  int16_t  trimUs[MAX_OUTPUTS];      // centre shift per output
  uint8_t  checksum;                 // must stay the last member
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
const uint8_t CFG_MAGIC[4]    = {'R', 'C', 'E', 0x03};
const uint8_t CFG_MAGIC_V2[4] = {'R', 'C', 'E', 0x02};
const uint8_t DEFAULT_PINS[MAX_OUTPUTS] = {2, 3, 4, 5, 6, 7, 8, 9, 10, 14, 15, 16};

ExpanderConfig cfg;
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

char     usbCmdBuf[224];
uint8_t  usbCmdIdx = 0;
bool     usbCmdOverflow = false;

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
  if (c.numChannels < 1 || c.numChannels > MAX_OUTPUTS || c.holdOnFailsafe > 1) return false;
  if (c.sbusEnabled > 1 || (c.reverseMask >> MAX_OUTPUTS) != 0) return false;
  if (c.srxl2Travel != TRAVEL_NORMAL && c.srxl2Travel != TRAVEL_WIDE) return false;
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) {
    if (!isValidProMicroPin(c.pins[i])) return false;
    if (c.channels[i] < 1 || c.channels[i] > MAX_CHANNELS) return false;
    if (c.trimUs[i] < -TRIM_MAX_US || c.trimUs[i] > TRIM_MAX_US) return false;
    if (i >= c.numChannels) continue;
    for (uint8_t j = 0; j < i; j++) {
      if (c.pins[j] == c.pins[i]) return false;
    }
  }
  return true;
}

void setDefaultConfig() {
  cfg.numChannels = 5;
  cfg.holdOnFailsafe = 1;
  cfg.sbusEnabled = 0;
  cfg.srxl2Travel = TRAVEL_NORMAL;
  cfg.reverseMask = 0;
  for (uint8_t i = 0; i < MAX_OUTPUTS; i++) {
    cfg.pins[i] = DEFAULT_PINS[i];
    cfg.channels[i] = 9 + i;
    cfg.trimUs[i] = 0;
  }
}

void saveConfigToEEPROM() {
  memcpy(cfg.magic, CFG_MAGIC, sizeof(CFG_MAGIC));
  cfg.checksum = calcConfigChecksum(cfg);
  EEPROM.put(0, cfg);                // writes only bytes that changed
}

// Settings of firmware 3.0 to 3.2: pins, channels and failsafe stay, the rest is new.
bool migrateConfigV2() {
  ConfigV2 old;
  EEPROM.get(0, old);
  if (memcmp(old.magic, CFG_MAGIC_V2, sizeof(CFG_MAGIC_V2)) != 0 ||
      old.checksum != xorChecksum(&old, offsetof(ConfigV2, checksum))) return false;
  setDefaultConfig();
  cfg.numChannels = old.numChannels;
  cfg.holdOnFailsafe = old.holdOnFailsafe ? 1 : 0;
  memcpy(cfg.pins, old.pins, sizeof(cfg.pins));
  memcpy(cfg.channels, old.channels, sizeof(cfg.channels));
  return isConfigUsable(cfg);
}

void loadConfigFromEEPROM() {
  EEPROM.get(0, cfg);
  if (memcmp(cfg.magic, CFG_MAGIC, sizeof(CFG_MAGIC)) == 0 &&
      cfg.checksum == calcConfigChecksum(cfg) && isConfigUsable(cfg)) return;
  if (!migrateConfigV2()) setDefaultConfig();
  saveConfigToEEPROM();
}

// ---- Servo outputs ---------------------------------------------------------
// Channel value -> pulse on the pin: reverse around 1500 us, then shift the centre.
uint16_t outputPulse(uint8_t i, uint16_t channelUs) {
  int us = channelUs;
  if (cfg.reverseMask & (1U << i)) us = 2 * PULSE_NEUTRAL_US - us;
  us += cfg.trimUs[i];
  return constrain(us, PULSE_MIN_US, PULSE_MAX_US);
}

// An output stays silent until its channel has been received once. That way no
// servo jumps to centre and no ESC sees half throttle at power-up.
void writeOutput(uint8_t i, uint16_t channelUs) {
  uint16_t us = outputPulse(i, channelUs);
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

void applyServoConfig() {
  detachOutputs();
  for (uint8_t i = 0; i < cfg.numChannels; i++) {
    uint16_t us = liveChannelUs[cfg.channels[i] - 1];
    if (us != 0) writeOutput(i, us);
  }
}

void writeChannelPulse(uint8_t chZeroBased, int us) {
  if (chZeroBased >= MAX_CHANNELS) return;
  us = constrain(us, PULSE_MIN_US, PULSE_MAX_US);
  liveChannelUs[chZeroBased] = (uint16_t)us;
  for (uint8_t i = 0; i < cfg.numChannels; i++) {
    if (cfg.channels[i] == chZeroBased + 1) writeOutput(i, (uint16_t)us);
  }
}

// Receiver reports failsafe, or the signal has gone: hold, or drive to 1500 us
// (plus the centre shift of the output).
void applyFailsafe() {
  if (cfg.holdOnFailsafe) return;
  for (uint8_t i = 0; i < cfg.numChannels; i++) {
    if (servoAttached[i]) writeChannelPulse(cfg.channels[i] - 1, PULSE_NEUTRAL_US);
  }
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
  } else if (now - scanStartMs > scanDwellMs) {
    uint8_t next = (scanMode + 1) % (cfg.sbusEnabled ? SBUS_SCAN_MODE + 1 : SBUS_SCAN_MODE);
    startScanMode(next, next == 0 ? SCAN_DWELL_115K_MS : SCAN_DWELL_OTHER_MS);
  }
}

// ---- USB command line (115200 baud, one command per line) ------------------
// Same command set as RC_Expander_Configurator.exe.
// PING      -> PONG|RCE_V3.3
// GET_CFG   -> CFG|count|hold|protocol|pin:ch,...|travel|sbus|reverse:trim,...
// SET_CFG|count|hold|pin:ch,...[|travel|sbus|reverse:trim,...]
//           -> OK|SAVED or ERR|reason. Without the last three fields (app 3.5
//              and older) those settings stay as they are.
// GET_LIVE  -> LIVE|protocol|us1,...,us20   received channels, 0 = not received
// RESET_DEF -> OK|SAVED
// GET_CFG always lists 12 outputs. travel: 400 or 500, trim: -200..200 us.
void sendConfigResponse() {
  Serial.print(F("CFG|"));
  Serial.print(cfg.numChannels);
  Serial.print('|');
  Serial.print(cfg.holdOnFailsafe);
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
  Serial.println();
}

void activateAndSaveConfig(const ExpanderConfig& newCfg) {
  detachOutputs();
  cfg = newCfg;
  saveConfigToEEPROM();
  applyServoConfig();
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
  int a, b;
  if (!tokCount || !tokHold || !tokMap) return F("ERR|FORMAT");
  if (tokTravel && !tokExtra) return F("ERR|FORMAT"); // all three new fields or none
  if (strtok(NULL, "|")) return F("ERR|FORMAT");

  if (!parseNumber(tokCount, 1, MAX_OUTPUTS, a)) return F("ERR|COUNT");
  newCfg.numChannels = a;
  if (!parseNumber(tokHold, 0, 1, a)) return F("ERR|FORMAT");
  newCfg.holdOnFailsafe = a;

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
  return isConfigUsable(newCfg) ? NULL : F("ERR|DUPLICATE_PIN");
}

void handleSetConfigCommand(char* args) {
  ExpanderConfig newCfg = cfg;       // change nothing until everything is checked
  const __FlashStringHelper* error = parseConfig(args, newCfg);
  if (error) Serial.println(error);
  else activateAndSaveConfig(newCfg);
}

void handleUsbCommand(char* line) {
  if (strcmp(line, "PING") == 0) {
    Serial.println(F("PONG|RCE_V3.3"));
  } else if (strcmp(line, "GET_CFG") == 0) {
    sendConfigResponse();
  } else if (strncmp(line, "SET_CFG|", 8) == 0) {
    handleSetConfigCommand(line + 8);
  } else if (strcmp(line, "GET_LIVE") == 0) {
    sendLiveResponse();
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
  srxlInitDevice(SRXL_DEVICE_ID, SRXL_DEVICE_PRIORITY, SRXL_DEVICE_INFO, 0x52434531UL);
  startScanMode(0, FIRST_DWELL_MS);
}

void loop() {
  serviceReceiver();
  serviceUsb();
}
