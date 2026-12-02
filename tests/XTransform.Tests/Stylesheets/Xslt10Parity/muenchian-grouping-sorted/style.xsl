<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="xml" omit-xml-declaration="yes"/>
<xsl:key name="k" match="tag" use="."/>
<xsl:template match="/"><tags><xsl:for-each select="//tag[generate-id() = generate-id(key('k', .)[1])]"><xsl:sort select="."/><t name="{.}" n="{count(key('k', .))}"/></xsl:for-each></tags></xsl:template>
</xsl:stylesheet>
