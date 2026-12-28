// spm_srxl_config.h - Multi_RC_Expander v3.3
// Included automatically by spm_srxl.h (after its typedefs). Do not include it yourself.
#ifndef _SRXL_CONFIG_H_
#define _SRXL_CONFIG_H_

#ifdef __cplusplus
extern "C" {
#endif

// ---- Device settings ------------------------------------------------------
#define SRXL_NUM_OF_BUSES          1
#define SRXL_DEVICE_ID             0x30   // Flight-controller class, unit 0: announces itself
#define SRXL_DEVICE_PRIORITY       20
#define SRXL_DEVICE_INFO           (SRXL_DEVINFO_NO_RF)
#define SRXL_SUPPORTED_BAUD_RATES  0      // 0 = 115200 baud only
#define SRXL_CRC_OPTIMIZE_MODE     SRXL_CRC_OPTIMIZE_SIZE
// SRXL_INCLUDE_MASTER_CODE stays undefined: the expander is never bus master.

// ---- Implemented in Multi_RC_Expander.ino ---------------------------------
void uartSetBaud(uint8_t uart, uint32_t baudRate);
void uartTransmit(uint8_t uart, uint8_t* pBuffer, uint8_t length);
void userProvidedReceivedChannelData(SrxlChannelData* pChannelData, bool isFailsafe);

// ---- The six callbacks that spm_srxl.c calls ------------------------------
static inline void srxlChangeBaudRate(uint8_t uart, uint32_t baudRate)
{
    uartSetBaud(uart, baudRate);
}

static inline void srxlSendOnUart(uint8_t uart, uint8_t* pBuffer, uint8_t length)
{
    uartTransmit(uart, pBuffer, length);
}

static inline void srxlReceivedChannelData(SrxlChannelData* pChannelData, bool isFailsafe)
{
    userProvidedReceivedChannelData(pChannelData, isFailsafe);
}

static inline void srxlFillTelemetry(SrxlTelemetryData* pTelemetry)
{
    // Sensor ID 0 = "no data". The reply itself is still required by the bus master.
    for (uint8_t i = 0; i < sizeof(pTelemetry->raw); i++) pTelemetry->raw[i] = 0;
}

static inline bool srxlOnBind(SrxlFullID device, SrxlBindData info)
{
    (void)device;
    (void)info;
    return false;
}

static inline void srxlOnVtx(SrxlVtxData* pVtxData)
{
    (void)pVtxData;
}

#ifdef __cplusplus
} // extern "C"
#endif

#endif // _SRXL_CONFIG_H_
