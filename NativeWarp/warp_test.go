package main

import (
	"bytes"
	"compress/zlib"
	"crypto/ecdh"
	"crypto/rand"
	"encoding/base64"
	"encoding/binary"
	"encoding/json"

	"fmt"
	M "github.com/sagernet/sing/common/metadata"
	"github.com/sagernet/sing/common/uot"
	"github.com/sagernet/sing/protocol/socks"
	"github.com/sagernet/sing/protocol/socks/socks5"
	"io"
	"net"

	"net/netip"
	"strings"
	"testing"
	"time"
)

func TestTunnel(t *testing.T) {
	for _, ver := range []string{"2.0", "3.0", "3.1"} {
		t.Run(ver, func(t *testing.T) {
			k, _ := ecdh.X25519().GenerateKey(rand.Reader)
			clientKey, err := ecdh.X25519().GenerateKey(rand.Reader)
			if err != nil {
				t.Fatal(err)
			}
			opts := "Jc = 19\nJmin = 584\nJmax = 983\n"
			if ver != "2.0" {
				opts += "RekeyAfterTime = 100-120\n"
			}
			if ver == "3.1" {
				opts += "ContentPaddingAddition = 10-100\n"
			}
			config := fmt.Sprintf("[Interface]\nPrivateKey = %s\nAddress = 10.0.0.2/24\nAddress = fd00::2/64\n%s[Peer]\nPublicKey = %s\nEndpoint = example.org:51820\nAllowedIPs = 0.0.0.0/0\nAllowedIPs = ::/0\n", base64.StdEncoding.EncodeToString(clientKey.Bytes()), opts, base64.StdEncoding.EncodeToString(k.PublicKey().Bytes()))
			plain := strings.Replace(config, opts, "", 1)
			if _, err := parse(plain + "PresharedKey = " + base64.StdEncoding.EncodeToString(k.Bytes()) + "\n"); err != nil {
				t.Fatal("plain WireGuard with preshared key", err)
			}
			for _, badEndpoint := range []string{"127.0.0.1:51820", "10.0.0.1:51820", "example.org:0", "example.org:70000"} {
				if _, err := parse(strings.Replace(plain, "example.org:51820", badEndpoint, 1)); err == nil {
					t.Fatal("unsafe endpoint")
				}
			}
			var e error
			for _, bad := range []string{"PostUp = x", "Endpoint = 127.0.0.1:1234", "[Peer]", "PrivateKey = x"} {
				if _, e = parse(config + "\n" + bad); e == nil {
					t.Fatal("unsafe profile accepted")
				}
			}
			first, err := bindingRequest()
			second, err2 := bindingRequest()
			if err != nil || err2 != nil || first == second || !packet(first) {
				t.Fatal("binding request")
			}
			config = strings.Replace(config, "[Peer]", "I1 = "+first+"\nI2 = \nI5 =\n[Peer]", 1)
			if _, err := parse(strings.Replace(config, "Jc = 19", "Jc = 25", 1)); err != nil {
				t.Fatal("Jc 25 rejected")
			}
			if _, err := parse(strings.Replace(config, "Jc = 19", "Jc = 26", 1)); err == nil {
				t.Fatal("Jc limit")
			}
			custom := ""
			if ver == "3.1" {
				custom = "s1=21\ns2=43\ns3=7\ns4=8\nh1=10001-10020\nh2=21001-21100\nh3=31001\nh4=41001\n"
				config = strings.Replace(config, "[Peer]", custom+"[Peer]", 1)
			}
			inner, _ := json.Marshal(map[string]string{"config": config})
			data, _ := json.Marshal(map[string]any{"containers": []any{map[string]any{"container": "amnezia-awg", "awg": map[string]string{"last_config": string(inner)}}}})
			var compressed bytes.Buffer
			binary.Write(&compressed, binary.BigEndian, uint32(len(data)))
			writer := zlib.NewWriter(&compressed)
			writer.Write(data)
			writer.Close()
			for _, input := range []string{string(data), "vpn://" + base64.RawURLEncoding.EncodeToString(compressed.Bytes()), "vpn://" + base64.RawURLEncoding.EncodeToString(data)} {
				if decoded, err := clientConfig(input); err != nil || decoded != config {
					t.Fatal("export import failed", err)
				}
			}
			p, e := parse(config)
			if e != nil {
				t.Fatal(e)
			}
			sock, e := net.ListenPacket("udp4", "127.0.0.1:0")
			if e != nil {
				t.Fatal(e)
			}
			port := sock.LocalAddr().(*net.UDPAddr).Port
			sock.Close()
			server := profile{mtu: 1280, addresses: []netip.Addr{netip.MustParseAddr("10.0.0.1")},
				config: fmt.Sprintf("listen_port=%d\nprivate_key=%x\n"+custom+"public_key=%s\nallowed_ip=10.0.0.2/32\n", port, k.Bytes(), fmt.Sprintf("%x", clientKey.PublicKey().Bytes()))}
			sd, ss, e := server.open(netip.MustParseAddrPort("127.0.0.1:1"))
			if e != nil {
				t.Fatal("server", e)
			}
			defer sd.Close()
			cd, cs, e := p.open(netip.MustParseAddrPort(fmt.Sprintf("127.0.0.1:%d", port)))
			if e != nil {
				t.Fatal("client", e)
			}
			defer cd.Close()
			addr := netip.MustParseAddrPort("10.0.0.1:8080")
			listener, e := ss.ListenTCPAddrPort(addr)
			if e != nil {
				t.Fatal(e)
			}
			defer listener.Close()
			go func() {
				c, e := listener.Accept()
				if e == nil {
					defer c.Close()
					io.CopyN(c, c, 4)
				}
			}()
			u, e := ss.ListenUDPAddrPort(addr)
			if e != nil {
				t.Fatal(e)
			}
			defer u.Close()
			go func() {
				b := make([]byte, 16)
				n, remote, e := u.ReadFrom(b)
				if e == nil {
					u.WriteTo(b[:n], remote)
				}
			}()
			for _, udp := range []bool{false, true} {
				a, b := net.Pipe()
				defer a.Close()
				go serve(b, cs, "fixture", p.addresses)
				a.SetDeadline(time.Now().Add(6 * time.Second))
				target := M.SocksaddrFromNet(net.TCPAddrFromAddrPort(addr))
				dest := target
				if udp {
					dest = uot.RequestDestination(2)
				}
				_, e = socks.ClientHandshake5(a, socks5.CommandConnect, dest, "honey", "fixture")
				if e != nil {
					t.Fatal(e)
				}
				var tunnel net.Conn = a
				if udp {
					req := uot.Request{IsConnect: true, Destination: target}
					if uot.WriteRequest(a, req) != nil {
						t.Fatal("uot")
					}
					tunnel = uot.NewConn(a, req)
				}
				if _, e = tunnel.Write([]byte("test")); e != nil {
					t.Fatal(e)
				}
				var data [4]byte
				if _, e = io.ReadFull(tunnel, data[:]); e != nil || string(data[:]) != "test" {
					t.Fatal("echo", udp, e)
				}
				a.Close()
			}
		})
	}
}
