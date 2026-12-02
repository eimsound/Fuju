// Decodes an image with ImageIO and draws it into an 8-bit sRGB bitmap (premultiplied RGBA), which converts its
// colours by its profile, gamma and chromaticities. Prints width and height (little-endian uint32) and the pixels
// to standard output. Used by tools/images/pngsuite_references.py.
import CoreGraphics
import Foundation
import ImageIO

let url = URL(fileURLWithPath: CommandLine.arguments[1])
guard let source = CGImageSourceCreateWithURL(url as CFURL, nil),
      let image = CGImageSourceCreateImageAtIndex(source, 0, nil) else { exit(1) }
let width = image.width, height = image.height
var pixels = [UInt8](repeating: 0, count: width * height * 4)
let srgb = CGColorSpace(name: CGColorSpace.sRGB)!
pixels.withUnsafeMutableBytes { buffer in
    let context = CGContext(data: buffer.baseAddress, width: width, height: height, bitsPerComponent: 8,
                            bytesPerRow: width * 4, space: srgb,
                            bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    context.interpolationQuality = .none
    context.draw(image, in: CGRect(x: 0, y: 0, width: width, height: height))
}
var header = [UInt32(width).littleEndian, UInt32(height).littleEndian]
FileHandle.standardOutput.write(Data(bytes: &header, count: 8))
FileHandle.standardOutput.write(Data(pixels))
