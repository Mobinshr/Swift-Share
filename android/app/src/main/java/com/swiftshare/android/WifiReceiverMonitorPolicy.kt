package com.swiftshare.android

internal object WifiReceiverMonitorPolicy {
    /**
     * A receiver is rebound only after its original local Wi-Fi address has
     * disappeared and a different live Wi-Fi address is available.
     */
    fun shouldRebind(
        boundAddress: String?,
        boundAddressStillAssigned: Boolean,
        replacementAddress: String?
    ): Boolean =
        !boundAddress.isNullOrBlank() &&
            !boundAddressStillAssigned &&
            !replacementAddress.isNullOrBlank() &&
            replacementAddress != boundAddress
}
