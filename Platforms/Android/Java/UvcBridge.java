package com.punchkioskmobile.usb;

import android.content.Context;
import android.hardware.usb.UsbDevice;
import android.util.Log;
import android.view.Surface;
import com.serenegiant.usb.USBMonitor;
import com.serenegiant.usb.UVCCamera;

public final class UvcBridge {
    private USBMonitor monitor;
    private USBMonitor.UsbControlBlock control;
    private UVCCamera camera;

    public static UvcBridge open(Context context, UsbDevice device, Surface surface) {
        UvcBridge bridge = new UvcBridge();
        try {
            // Permission is granted by MAUI before this call; no legacy USB
            // permission PendingIntent or broadcast receiver is registered here.
            bridge.monitor = new USBMonitor(context, new USBMonitor.OnDeviceConnectListener() {
                public void onAttach(UsbDevice d) { }
                public void onDettach(UsbDevice d) { }
                public void onConnect(UsbDevice d, USBMonitor.UsbControlBlock c, boolean fresh) { }
                public void onDisconnect(UsbDevice d, USBMonitor.UsbControlBlock c) { }
                public void onCancel(UsbDevice d) { }
            });
            bridge.control = bridge.monitor.openDevice(device);
            bridge.camera = new UVCCamera();
            bridge.camera.open(bridge.control);
            Log.i("PunchKioskUsb", "UVC supported modes: " + bridge.camera.getSupportedSize());
            try {
                bridge.camera.setPreviewSize(640, 480, 1, 30, UVCCamera.FRAME_FORMAT_MJPEG, 1.0f);
                Log.i("PunchKioskUsb", "Direct USB stream: 640x480 MJPEG");
            } catch (IllegalArgumentException unsupported) {
                bridge.camera.setPreviewSize(640, 480, 1, 30, UVCCamera.FRAME_FORMAT_YUYV, 1.0f);
                Log.i("PunchKioskUsb", "Direct USB stream: 640x480 YUYV");
            }
            bridge.camera.setPreviewDisplay(surface);
            bridge.camera.startPreview();
            return bridge;
        } catch (RuntimeException | Error failure) {
            bridge.close();
            throw failure;
        }
    }

    public synchronized void close() {
        try {
            if (camera != null) camera.destroy();
        } finally {
            camera = null;
            try {
                if (control != null) control.close();
            } finally {
                control = null;
                if (monitor != null) monitor.destroy();
                monitor = null;
            }
        }
    }
}
